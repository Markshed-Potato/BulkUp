using System.Security.Claims;
using System.Threading.RateLimiting;
using System.Globalization;
using BulkUp.Components;
using BulkUp.Data;
using BulkUp.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();

var databaseProvider = builder.Configuration["Database:Provider"] ?? "Sqlite";
var usePostgres = string.Equals(databaseProvider, "Postgres", StringComparison.OrdinalIgnoreCase);
var connectionString = builder.Configuration.GetConnectionString("BulkUp");
var supabaseUrl = builder.Configuration["Supabase:Url"];
var supabaseAnonKey = builder.Configuration["Supabase:AnonKey"];
const string AccessTokenClaim = "bulk:access-token";
const string RefreshTokenClaim = "bulk:refresh-token";
const string AccessTokenExpiresClaim = "bulk:access-token-expires";

if (int.TryParse(Environment.GetEnvironmentVariable("PORT"), out var configuredPort) && configuredPort is > 0 and < 65536)
    builder.WebHost.UseUrls($"http://0.0.0.0:{configuredPort}");

if (usePostgres && string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Set ConnectionStrings:BulkUp to your Supabase Postgres connection string.");

if (!builder.Environment.IsDevelopment() &&
    (!usePostgres || string.IsNullOrWhiteSpace(supabaseUrl) || string.IsNullOrWhiteSpace(supabaseAnonKey)))
{
    throw new InvalidOperationException(
        "Production requires Database:Provider=Postgres and the Supabase:Url and Supabase:AnonKey settings.");
}
if (!builder.Environment.IsDevelopment() &&
    (!Uri.TryCreate(supabaseUrl, UriKind.Absolute, out var supabaseUri) || supabaseUri.Scheme != Uri.UriSchemeHttps))
{
    throw new InvalidOperationException("Supabase:Url must be an HTTPS URL in production.");
}

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthorization();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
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
        options.ExpireTimeSpan = TimeSpan.FromDays(14);
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = async context =>
        {
            var principal = context.Principal;
            var accessExpiresValue = principal?.FindFirstValue(AccessTokenExpiresClaim);
            if (!long.TryParse(accessExpiresValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var accessExpires))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            if (DateTimeOffset.FromUnixTimeSeconds(accessExpires) > DateTimeOffset.UtcNow.AddMinutes(1))
                return;

            var refreshToken = principal?.FindFirstValue(RefreshTokenClaim);
            var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(refreshToken) || string.IsNullOrWhiteSpace(userId))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            var auth = context.HttpContext.RequestServices.GetRequiredService<SupabaseAuthService>();
            SupabaseAuthResult refreshed;
            try
            {
                refreshed = await auth.RefreshAsync(refreshToken, context.HttpContext.RequestAborted);
            }
            catch (HttpRequestException exception)
            {
                context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>()
                    .LogWarning(exception, "Supabase session refresh failed; ending the local session.");
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }
            catch (TaskCanceledException exception) when (!context.HttpContext.RequestAborted.IsCancellationRequested)
            {
                context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>()
                    .LogWarning(exception, "Supabase session refresh timed out; ending the local session.");
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }
            if (!refreshed.Succeeded || !string.Equals(refreshed.UserId, userId, StringComparison.OrdinalIgnoreCase))
            {
                context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>()
                    .LogInformation("Supabase rejected a refresh token; ending the local session.");
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            var claims = principal!.Claims
                .Where(claim => claim.Type != AccessTokenClaim &&
                    claim.Type != RefreshTokenClaim &&
                    claim.Type != AccessTokenExpiresClaim)
                .ToList();
            claims.Add(new Claim(AccessTokenClaim, refreshed.AccessToken!));
            claims.Add(new Claim(RefreshTokenClaim, refreshed.RefreshToken!));
            claims.Add(new Claim(AccessTokenExpiresClaim,
                DateTimeOffset.UtcNow.AddSeconds(refreshed.ExpiresIn).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)));
            context.ReplacePrincipal(new ClaimsPrincipal(new ClaimsIdentity(
                claims, CookieAuthenticationDefaults.AuthenticationScheme)));
            context.ShouldRenew = true;
        };
    });
builder.Services.AddDataProtection()
    .SetApplicationName("BulkUp")
    .PersistKeysToDbContext<AppDbContext>();
builder.Services.AddHttpClient("SupabaseAuth", client => client.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddScoped<SupabaseAuthService>();
builder.Services.AddScoped<AccountDataProvisioner>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<WorkoutService>();
builder.Services.AddScoped<NutritionService>();
builder.Services.AddScoped<ProgressService>();
builder.Services.AddHealthChecks();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 12,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    if (!builder.Environment.IsDevelopment())
    {
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        options.ForwardLimit = 1;
    }
});
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (usePostgres)
        options.UseNpgsql(NormalizePostgresConnectionString(connectionString!));
    else
        options.UseSqlite(connectionString ?? "Data Source=bulkup.db");
});

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (usePostgres)
        await PostgresDatabaseInitializer.InitializeAsync(db);
    else
        await db.Database.MigrateAsync();
}

app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapPost("/account/register", async (
    [FromForm] RegisterForm form,
    SupabaseAuthService supabase,
    AccountDataProvisioner provisioner,
    CancellationToken cancellationToken) =>
{
    var validationResults = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
    if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            form, new System.ComponentModel.DataAnnotations.ValidationContext(form), validationResults, validateAllProperties: true))
        return Results.LocalRedirect("/signup?error=Please%20check%20your%20name%20and%20email.");

    if (!string.Equals(form.Password, form.ConfirmPassword, StringComparison.Ordinal))
        return Results.LocalRedirect("/signup?error=Passwords%20do%20not%20match.");

    if (!IsStrongPassword(form.Password))
        return Results.LocalRedirect("/signup?error=Use%20at%20least%2010%20characters%20with%20uppercase%2C%20lowercase%2C%20a%20number%2C%20and%20a%20symbol.");

    var result = await supabase.SignUpAsync(form.Email.Trim(), form.Password, cancellationToken);
    if (!result.Succeeded)
        return Results.LocalRedirect($"/signup?error={Uri.EscapeDataString(result.Error ?? "Could not create your account.")}");

    await provisioner.EnsureProvisionedAsync(result.UserId!, form.Name.Trim());
    return Results.LocalRedirect("/login?registered=1");
}).RequireRateLimiting("auth");

app.MapPost("/account/login", async (
    [FromForm] LoginForm form,
    SupabaseAuthService supabase,
    AccountDataProvisioner provisioner,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var validationResults = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
    if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            form, new System.ComponentModel.DataAnnotations.ValidationContext(form), validationResults, validateAllProperties: true))
        return Results.LocalRedirect("/login?error=Please%20enter%20a%20valid%20email%20and%20password.");

    var result = await supabase.SignInAsync(form.Email.Trim(), form.Password, cancellationToken);
    if (!result.Succeeded)
        return Results.LocalRedirect($"/login?error={Uri.EscapeDataString(result.Error ?? "Email or password is incorrect.")}");

    var userId = result.UserId!;
    var email = result.Email ?? form.Email.Trim();
    await provisioner.EnsureProvisionedAsync(userId, email.Split('@')[0]);
    var claims = new[]
    {
        new Claim(ClaimTypes.NameIdentifier, userId),
        new Claim(ClaimTypes.Name, email),
        new Claim(ClaimTypes.Email, email),
        new Claim(AccessTokenClaim, result.AccessToken!),
        new Claim(RefreshTokenClaim, result.RefreshToken!),
        new Claim(AccessTokenExpiresClaim,
            DateTimeOffset.UtcNow.AddSeconds(result.ExpiresIn).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))
    };
    var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, new AuthenticationProperties
    {
        IsPersistent = form.RememberMe,
        ExpiresUtc = DateTimeOffset.UtcNow.Add(form.RememberMe ? TimeSpan.FromDays(14) : TimeSpan.FromHours(12))
    });
    return Results.LocalRedirect("/");
}).RequireRateLimiting("auth");

app.MapPost("/account/logout", async (
    HttpContext context,
    SupabaseAuthService supabase,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    var accessToken = context.User.FindFirstValue(AccessTokenClaim);
    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    if (!string.IsNullOrWhiteSpace(accessToken))
    {
        try
        {
            var error = await supabase.RevokeSessionAsync(accessToken, cancellationToken);
            if (error is not null)
                logger.LogWarning("Supabase session revocation failed during local sign-out: {Error}", error);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Supabase session revocation was unavailable during local sign-out.");
        }
        catch (TaskCanceledException exception)
        {
            logger.LogWarning(exception, "Supabase session revocation timed out during local sign-out.");
        }
    }

    return Results.LocalRedirect("/login");
}).RequireAuthorization();

app.MapGet("/healthz", async (AppDbContext db, CancellationToken cancellationToken) =>
    await db.Database.CanConnectAsync(cancellationToken)
        ? Results.Ok(new { status = "ok" })
        : Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

static bool IsStrongPassword(string password) =>
    password.Length >= 10 &&
    password.Any(char.IsUpper) &&
    password.Any(char.IsLower) &&
    password.Any(char.IsDigit) &&
    password.Any(character => !char.IsLetterOrDigit(character));

static string NormalizePostgresConnectionString(string connectionString)
{
    connectionString = connectionString.Trim();
    var isPostgresUri =
        connectionString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
        connectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase);

    if (isPostgresUri)
    {
        if (connectionString.Any(char.IsWhiteSpace) ||
            !Uri.TryCreate(connectionString, UriKind.Absolute, out var uri) ||
            (uri.Scheme != "postgres" && uri.Scheme != "postgresql"))
        {
            throw new InvalidOperationException(
                "The Supabase Postgres URL is malformed. Remove spaces and URL-encode special characters in the username or password.");
        }

        var credentials = uri.UserInfo.Split(':', 2);
        if (credentials.Length != 2)
            throw new InvalidOperationException(
                "The Supabase Postgres URL must include a username and password. URL-encode special characters in either value.");

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort ? 5432 : uri.Port,
            Database = uri.AbsolutePath.Trim('/'),
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = Uri.UnescapeDataString(credentials[1]),
            SslMode = SslMode.Require,
            MaxPoolSize = 10
        };

        return builder.ConnectionString;
    }

    var connectionStringBuilder = new NpgsqlConnectionStringBuilder(connectionString);
    if (connectionStringBuilder.SslMode is SslMode.Disable or SslMode.Prefer)
        connectionStringBuilder.SslMode = SslMode.Require;
    connectionStringBuilder.MaxPoolSize = Math.Min(connectionStringBuilder.MaxPoolSize, 10);
    return connectionStringBuilder.ConnectionString;
}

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
