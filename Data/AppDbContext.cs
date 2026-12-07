using BulkUp.Models;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BulkUp.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<WorkoutRoutine> WorkoutRoutines => Set<WorkoutRoutine>();
    public DbSet<RoutineExercise> RoutineExercises => Set<RoutineExercise>();
    public DbSet<WorkoutSession> WorkoutSessions => Set<WorkoutSession>();
    public DbSet<ExerciseLog> ExerciseLogs => Set<ExerciseLog>();
    public DbSet<MealLog> MealLogs => Set<MealLog>();
    public DbSet<BodyWeightLog> BodyWeightLogs => Set<BodyWeightLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        if (Database.IsNpgsql())
        {
            modelBuilder.HasDefaultSchema("bulkup");
            var localDateConverter = new ValueConverter<DateTime, DateTime>(
                value => DateTime.SpecifyKind(value, DateTimeKind.Unspecified),
                value => DateTime.SpecifyKind(value, DateTimeKind.Local));
            modelBuilder.Entity<WorkoutSession>().Property(s => s.Date)
                .HasConversion(localDateConverter).HasColumnType("timestamp without time zone");
            modelBuilder.Entity<MealLog>().Property(m => m.Date)
                .HasConversion(localDateConverter).HasColumnType("timestamp without time zone");
            modelBuilder.Entity<BodyWeightLog>().Property(w => w.Date)
                .HasConversion(localDateConverter).HasColumnType("timestamp without time zone");
        }

        modelBuilder.Entity<UserProfile>().HasIndex(p => p.OwnerId).IsUnique();
        modelBuilder.Entity<DataProtectionKey>().ToTable("DataProtectionKeys");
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
