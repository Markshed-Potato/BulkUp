using BulkUp.Components;
using BulkUp.Data;
using BulkUp.Services;
using BulkUp.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthorization();
builder.Services
    .AddIdentityCore<BulkUpUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddSignInManager()
    .AddEntityFrameworkStores<AppDbContext>();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = builder.Environment.IsDevelopment() ? "BulkUp.Auth" : "__Host-BulkUp.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.Path = "/";
    options.LoginPath = "/login";
    options.AccessDeniedPath = "/login";
});
var connectionString = builder.Configuration.GetConnectionString("BulkUp")
    ?? "Data Source=bulkup.db";
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<WorkoutService>();
builder.Services.AddScoped<NutritionService>();
builder.Services.AddScoped<ProgressService>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapPost("/account/register", async (
    [FromForm] RegisterForm form,
    UserManager<BulkUpUser> userManager,
    AppDbContext db) =>
{
    var validationResults = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
    if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            form, new System.ComponentModel.DataAnnotations.ValidationContext(form), validationResults, validateAllProperties: true))
        return Results.LocalRedirect("/signup?error=Please%20check%20your%20name%20and%20email.");

    if (!string.Equals(form.Password, form.ConfirmPassword, StringComparison.Ordinal))
        return Results.LocalRedirect("/signup?error=Passwords%20do%20not%20match.");

    await using var transaction = await db.Database.BeginTransactionAsync();
    var isFirstAccount = !await db.Users.AnyAsync();
    var user = new BulkUpUser { UserName = form.Email.Trim(), Email = form.Email.Trim() };
    var result = await userManager.CreateAsync(user, form.Password);
    if (!result.Succeeded)
    {
        var error = Uri.EscapeDataString(string.Join(" ", result.Errors.Select(e => e.Description)));
        return Results.LocalRedirect($"/signup?error={error}");
    }

    if (isFirstAccount)
    {
        await db.WorkoutRoutines.Where(r => r.OwnerId == null)
            .ExecuteUpdateAsync(update => update.SetProperty(r => r.OwnerId, user.Id));
        await db.WorkoutSessions.Where(s => s.OwnerId == null)
            .ExecuteUpdateAsync(update => update.SetProperty(s => s.OwnerId, user.Id));
        await db.MealLogs.Where(m => m.OwnerId == null)
            .ExecuteUpdateAsync(update => update.SetProperty(m => m.OwnerId, user.Id));
        await db.BodyWeightLogs.Where(w => w.OwnerId == null)
            .ExecuteUpdateAsync(update => update.SetProperty(w => w.OwnerId, user.Id));

        var legacyProfile = await db.UserProfiles.Where(p => p.OwnerId == null).OrderBy(p => p.Id).FirstOrDefaultAsync();
        if (legacyProfile is not null)
        {
            legacyProfile.OwnerId = user.Id;
            legacyProfile.Name = form.Name.Trim();
            await db.SaveChangesAsync();
        }
    }

    await DatabaseSeeder.SeedAsync(db, user.Id, form.Name.Trim());
    await transaction.CommitAsync();
    return Results.LocalRedirect("/login?registered=1");
});
app.MapPost("/account/login", async (
    [FromForm] LoginForm form,
    SignInManager<BulkUpUser> signInManager) =>
{
    var validationResults = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
    if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            form, new System.ComponentModel.DataAnnotations.ValidationContext(form), validationResults, validateAllProperties: true))
        return Results.LocalRedirect("/login?error=Please%20enter%20a%20valid%20email%20and%20password.");

    var result = await signInManager.PasswordSignInAsync(
        form.Email.Trim(), form.Password, form.RememberMe, lockoutOnFailure: true);
    return result.Succeeded
        ? Results.LocalRedirect("/")
        : Results.LocalRedirect("/login?error=Email%20or%20password%20is%20incorrect%2C%20or%20the%20account%20is%20temporarily%20locked.");
});
app.MapPost("/account/logout", async (
    [FromForm] LogoutForm form,
    SignInManager<BulkUpUser> signInManager) =>
{
    await signInManager.SignOutAsync();
    return Results.LocalRedirect("/login");
}).RequireAuthorization();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public sealed class RegisterForm
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(80)]
    public string Name { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.EmailAddress]
    public string Email { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    public string Password { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class LoginForm
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.EmailAddress]
    public string Email { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    public string Password { get; set; } = "";

    public bool RememberMe { get; set; }
}

public sealed class LogoutForm
{
}
