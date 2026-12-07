using BulkUp.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BulkUp.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<BulkUpUser>(options)
{
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<WorkoutRoutine> WorkoutRoutines => Set<WorkoutRoutine>();
    public DbSet<RoutineExercise> RoutineExercises => Set<RoutineExercise>();
    public DbSet<WorkoutSession> WorkoutSessions => Set<WorkoutSession>();
    public DbSet<ExerciseLog> ExerciseLogs => Set<ExerciseLog>();
    public DbSet<MealLog> MealLogs => Set<MealLog>();
    public DbSet<BodyWeightLog> BodyWeightLogs => Set<BodyWeightLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UserProfile>().HasIndex(p => p.OwnerId).IsUnique();
        modelBuilder.Entity<UserProfile>().HasOne<BulkUpUser>().WithMany().HasForeignKey(p => p.OwnerId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<WorkoutRoutine>().HasOne<BulkUpUser>().WithMany().HasForeignKey(r => r.OwnerId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<WorkoutSession>().HasOne<BulkUpUser>().WithMany().HasForeignKey(s => s.OwnerId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<MealLog>().HasOne<BulkUpUser>().WithMany().HasForeignKey(m => m.OwnerId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BodyWeightLog>().HasOne<BulkUpUser>().WithMany().HasForeignKey(w => w.OwnerId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<WorkoutRoutine>()
            .HasMany(r => r.Exercises)
            .WithOne(e => e.WorkoutRoutine)
            .HasForeignKey(e => e.WorkoutRoutineId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<WorkoutSession>()
            .HasMany(s => s.ExerciseLogs)
            .WithOne(e => e.WorkoutSession)
            .HasForeignKey(e => e.WorkoutSessionId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<MealLog>().Property(m => m.Category).HasConversion<string>();
        modelBuilder.Entity<RoutineExercise>().HasIndex(e => new { e.WorkoutRoutineId, e.SortOrder });
    }
}
