using BulkUp.Data;
using BulkUp.Models;
using Microsoft.EntityFrameworkCore;

namespace BulkUp.Services;

public sealed record WorkoutSetInput(string ExerciseName, int SetNumber, double WeightKg, int Reps, double? Rpe);

public sealed class WorkoutService(AppDbContext db, CurrentUser currentUser)
{
    public async Task<List<WorkoutRoutine>> GetRoutinesAsync()
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        return await db.WorkoutRoutines.Where(r => r.OwnerId == ownerId)
            .Include(r => r.Exercises).OrderBy(r => r.Name).ToListAsync();
    }

    public async Task<WorkoutRoutine> CreateRoutineAsync(string name, string splitDay, IEnumerable<string> exerciseNames)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        var routine = new WorkoutRoutine
        {
            OwnerId = ownerId,
            Name = name.Trim(),
            SplitDay = splitDay.Trim(),
            IsCustom = true,
            Exercises = exerciseNames.Where(x => !string.IsNullOrWhiteSpace(x)).Select((name, i) =>
                new RoutineExercise { ExerciseName = name.Trim(), SortOrder = i }).ToList()
        };
        db.WorkoutRoutines.Add(routine);
        await db.SaveChangesAsync();
        return routine;
    }

    public async Task<WorkoutRoutine?> UpdateRoutineAsync(int id, string name, string splitDay, IEnumerable<string> exerciseNames)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        var routine = await db.WorkoutRoutines.Include(r => r.Exercises)
            .FirstOrDefaultAsync(r => r.Id == id && r.OwnerId == ownerId && r.IsCustom);
        if (routine is null) return null;
        routine.Name = name.Trim();
        routine.SplitDay = splitDay.Trim();
        db.RoutineExercises.RemoveRange(routine.Exercises);
        routine.Exercises = exerciseNames.Where(x => !string.IsNullOrWhiteSpace(x)).Select((exercise, i) =>
            new RoutineExercise { ExerciseName = exercise.Trim(), SortOrder = i }).ToList();
        await db.SaveChangesAsync();
        return routine;
    }

    public async Task DeleteRoutineAsync(int id)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        var routine = await db.WorkoutRoutines.FirstOrDefaultAsync(r => r.Id == id && r.OwnerId == ownerId);
        if (routine is null || !routine.IsCustom)
            return;
        db.WorkoutRoutines.Remove(routine);
        await db.SaveChangesAsync();
    }

    public async Task<List<WorkoutSession>> GetRecentSessionsAsync(int count = 6)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        return await db.WorkoutSessions.Where(s => s.OwnerId == ownerId).Include(s => s.ExerciseLogs)
            .OrderByDescending(s => s.Date).Take(count).ToListAsync();
    }

    public async Task DeleteSessionAsync(int id)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        var session = await db.WorkoutSessions.FirstOrDefaultAsync(s => s.Id == id && s.OwnerId == ownerId);
        if (session is null) return;
        db.WorkoutSessions.Remove(session);
        await db.SaveChangesAsync();
    }

    public async Task<List<ExerciseLog>> GetRecentPrsAsync(int count = 5)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        return await db.ExerciseLogs.Include(e => e.WorkoutSession)
            .Where(e => e.WorkoutSession.OwnerId == ownerId)
            .Where(e => e.IsPersonalRecord).OrderByDescending(e => e.WorkoutSession.Date)
            .Take(count).ToListAsync();
    }

    public async Task<bool> SaveSessionAsync(string? routineName, int durationMinutes, string? notes, IEnumerable<WorkoutSetInput> sets, int? sessionId = null)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        var inputs = sets.Where(s => !string.IsNullOrWhiteSpace(s.ExerciseName) && s.WeightKg > 0 && s.Reps > 0).ToList();
        var session = sessionId.HasValue
            ? await db.WorkoutSessions.Include(s => s.ExerciseLogs).FirstOrDefaultAsync(s => s.Id == sessionId.Value && s.OwnerId == ownerId)
                ?? throw new InvalidOperationException($"Workout session {sessionId.Value} was not found.")
            : new WorkoutSession { OwnerId = ownerId };

        if (sessionId.HasValue)
        {
            db.ExerciseLogs.RemoveRange(session.ExerciseLogs);
            session.ExerciseLogs.Clear();
        }

        session.RoutineName = routineName;
        session.DurationMinutes = Math.Max(0, durationMinutes);
        session.Notes = notes?.Trim();
        if (!sessionId.HasValue)
        {
            session.Date = DateTime.Now;
        }

        var hasPr = false;
        foreach (var group in inputs.GroupBy(s => s.ExerciseName.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var previous = await db.ExerciseLogs
                .Where(e => e.WorkoutSession.OwnerId == ownerId &&
                    e.ExerciseName.ToLower() == group.Key.ToLower() &&
                    (!sessionId.HasValue || e.WorkoutSessionId != sessionId.Value))
                .GroupBy(e => e.WorkoutSessionId)
                .Select(g => new { MaxWeight = g.Max(e => e.WeightKg), Volume = g.Sum(e => e.WeightKg * e.Reps) })
                .ToListAsync();
            var priorMaxWeight = previous.Select(x => x.MaxWeight).DefaultIfEmpty(0).Max();
            var priorMaxVolume = previous.Select(x => x.Volume).DefaultIfEmpty(0).Max();
            var newMaxWeight = group.Max(x => x.WeightKg);
            var newVolume = group.Sum(x => x.WeightKg * x.Reps);
            var isPr = newMaxWeight > priorMaxWeight || newVolume > priorMaxVolume;
            var recordSet = group.OrderByDescending(x => x.WeightKg).ThenByDescending(x => x.Reps).First();
            hasPr |= isPr;
            session.ExerciseLogs.AddRange(group.Select(x => new ExerciseLog
            {
                ExerciseName = group.Key,
                SetNumber = x.SetNumber,
                WeightKg = x.WeightKg,
                Reps = x.Reps,
                RPE = x.Rpe,
                IsPersonalRecord = isPr && x == recordSet
            }));
        }

        if (!sessionId.HasValue)
            db.WorkoutSessions.Add(session);
        await db.SaveChangesAsync();
        return hasPr;
    }
}
