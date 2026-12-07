using BulkUp.Models;
using Microsoft.EntityFrameworkCore;

namespace BulkUp.Data;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(AppDbContext db, string ownerId, string name)
    {
        if (await db.UserProfiles.AnyAsync(p => p.OwnerId == ownerId))
            return;

        var today = DateTime.Today;
        var profile = new UserProfile { OwnerId = ownerId, Name = name };
        var push = new WorkoutRoutine { OwnerId = ownerId, Name = "Push day", SplitDay = "Push", Exercises = [
            new() { ExerciseName = "Barbell bench press", MuscleGroup = "Chest", TargetSets = 4, MinReps = 6, MaxReps = 8, SortOrder = 0 },
            new() { ExerciseName = "Incline dumbbell press", MuscleGroup = "Chest", SortOrder = 1 },
            new() { ExerciseName = "Dumbbell shoulder press", MuscleGroup = "Shoulders", SortOrder = 2 },
            new() { ExerciseName = "Cable lateral raise", MuscleGroup = "Shoulders", SortOrder = 3 },
            new() { ExerciseName = "Triceps rope pushdown", MuscleGroup = "Arms", SortOrder = 4 }
        ] };
        var pull = new WorkoutRoutine { OwnerId = ownerId, Name = "Pull day", SplitDay = "Pull", Exercises = [
            new() { ExerciseName = "Barbell row", MuscleGroup = "Back", TargetSets = 4, SortOrder = 0 },
            new() { ExerciseName = "Lat pulldown", MuscleGroup = "Back", SortOrder = 1 },
            new() { ExerciseName = "Face pull", MuscleGroup = "Shoulders", SortOrder = 2 },
            new() { ExerciseName = "Dumbbell curl", MuscleGroup = "Arms", SortOrder = 3 }
        ] };
        var legs = new WorkoutRoutine { OwnerId = ownerId, Name = "Leg day", SplitDay = "Legs", Exercises = [
            new() { ExerciseName = "Barbell squat", MuscleGroup = "Legs", TargetSets = 4, MinReps = 5, MaxReps = 8, SortOrder = 0 },
            new() { ExerciseName = "Romanian deadlift", MuscleGroup = "Legs", SortOrder = 1 },
            new() { ExerciseName = "Leg press", MuscleGroup = "Legs", SortOrder = 2 },
            new() { ExerciseName = "Hanging leg raise", MuscleGroup = "Core", SortOrder = 3 }
        ] };
        var upper = new WorkoutRoutine { OwnerId = ownerId, Name = "Upper body", SplitDay = "Upper", Exercises = [
            new() { ExerciseName = "Barbell bench press", MuscleGroup = "Chest", SortOrder = 0 },
            new() { ExerciseName = "Barbell row", MuscleGroup = "Back", SortOrder = 1 },
            new() { ExerciseName = "Dumbbell shoulder press", MuscleGroup = "Shoulders", SortOrder = 2 },
            new() { ExerciseName = "Dumbbell curl", MuscleGroup = "Arms", SortOrder = 3 }
        ] };

        db.UserProfiles.Add(profile);
        db.WorkoutRoutines.AddRange(push, pull, legs, upper);
        for (var daysAgo = 13; daysAgo >= 0; daysAgo--)
        {
            var weight = 71.2 + (13 - daysAgo) * 0.06 + Math.Sin(daysAgo) * 0.12;
            db.BodyWeightLogs.Add(new BodyWeightLog { OwnerId = ownerId, Date = today.AddDays(-daysAgo), WeightKg = Math.Round(weight, 1) });
        }

        db.MealLogs.AddRange(
            new MealLog { OwnerId = ownerId, Date = today, MealName = "Peanut butter oats", Category = MealCategory.Breakfast, Calories = 620, ProteinG = 31, CarbsG = 72, FatsG = 24 },
            new MealLog { OwnerId = ownerId, Date = today, MealName = "Chicken & rice bowl", Category = MealCategory.Lunch, Calories = 740, ProteinG = 56, CarbsG = 88, FatsG = 16 },
            new MealLog { OwnerId = ownerId, Date = today, MealName = "Mass gainer shake", Category = MealCategory.PostWorkout, Calories = 510, ProteinG = 38, CarbsG = 68, FatsG = 10 },
            new MealLog { OwnerId = ownerId, Date = today, MealName = "Greek yogurt & berries", Category = MealCategory.Snack, Calories = 290, ProteinG = 22, CarbsG = 36, FatsG = 5 });

        var earlySession = new WorkoutSession { OwnerId = ownerId, Date = today.AddDays(-10).AddHours(17), DurationMinutes = 61, RoutineName = "Push day", Notes = "Building the base." };
        earlySession.ExerciseLogs.AddRange([
            new() { ExerciseName = "Barbell bench press", SetNumber = 1, WeightKg = 72.5, Reps = 8, RPE = 8 },
            new() { ExerciseName = "Barbell bench press", SetNumber = 2, WeightKg = 72.5, Reps = 7, RPE = 9 }
        ]);
        var middleSession = new WorkoutSession { OwnerId = ownerId, Date = today.AddDays(-6).AddHours(17), DurationMinutes = 65, RoutineName = "Push day", Notes = "Added a little weight." };
        middleSession.ExerciseLogs.AddRange([
            new() { ExerciseName = "Barbell bench press", SetNumber = 1, WeightKg = 77.5, Reps = 8, RPE = 8 },
            new() { ExerciseName = "Barbell bench press", SetNumber = 2, WeightKg = 77.5, Reps = 7, RPE = 9 }
        ]);
        var session = new WorkoutSession { OwnerId = ownerId, Date = today.AddDays(-1).AddHours(17), DurationMinutes = 68, RoutineName = "Push day", Notes = "Felt strong." };
        session.ExerciseLogs.AddRange([
            new() { ExerciseName = "Barbell bench press", SetNumber = 1, WeightKg = 80, Reps = 8, RPE = 8, IsPersonalRecord = true },
            new() { ExerciseName = "Barbell bench press", SetNumber = 2, WeightKg = 80, Reps = 7, RPE = 9 },
            new() { ExerciseName = "Incline dumbbell press", SetNumber = 1, WeightKg = 28, Reps = 10, RPE = 8, IsPersonalRecord = true }
        ]);
        db.WorkoutSessions.AddRange(earlySession, middleSession, session);
        await db.SaveChangesAsync();
    }
}
