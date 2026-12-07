using BulkUp.Data;
using BulkUp.Models;
using Microsoft.EntityFrameworkCore;

namespace BulkUp.Services;

public sealed record StrengthPoint(DateTime Date, double MaxWeightKg, double EstimatedOneRepMax);

public sealed class ProgressService(AppDbContext db, CurrentUser currentUser)
{
    public async Task<List<BodyWeightLog>> GetWeightHistoryAsync(int days = 90)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        return await db.BodyWeightLogs.Where(w => w.OwnerId == ownerId && w.Date >= DateTime.Today.AddDays(-days))
            .OrderBy(w => w.Date).ToListAsync();
    }

    public async Task AddWeightAsync(BodyWeightLog log)
    {
        log.OwnerId = await currentUser.GetRequiredIdAsync();
        log.Date = log.Date.Date;
        db.BodyWeightLogs.Add(log);
        await db.SaveChangesAsync();
        await SyncCurrentWeightAsync();
    }

    public async Task UpdateWeightAsync(BodyWeightLog log)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        var existing = await db.BodyWeightLogs.FirstOrDefaultAsync(w => w.Id == log.Id && w.OwnerId == ownerId);
        if (existing is null) return;
        existing.Date = log.Date.Date;
        existing.WeightKg = log.WeightKg;
        await db.SaveChangesAsync();
        await SyncCurrentWeightAsync();
    }

    public async Task DeleteWeightAsync(int id)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        var existing = await db.BodyWeightLogs.FirstOrDefaultAsync(w => w.Id == id && w.OwnerId == ownerId);
        if (existing is null) return;
        db.BodyWeightLogs.Remove(existing);
        await db.SaveChangesAsync();
        await SyncCurrentWeightAsync();
    }

    private async Task SyncCurrentWeightAsync()
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        var profile = await db.UserProfiles.FirstOrDefaultAsync(p => p.OwnerId == ownerId);
        var latest = await db.BodyWeightLogs.Where(w => w.OwnerId == ownerId).OrderByDescending(w => w.Date).FirstOrDefaultAsync();
        if (profile is not null && latest is not null)
            profile.CurrentWeightKg = latest.WeightKg;
        await db.SaveChangesAsync();
    }

    public async Task<List<string>> GetExercisesAsync()
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        return await db.ExerciseLogs.Where(e => e.WorkoutSession.OwnerId == ownerId)
            .Select(e => e.ExerciseName).Distinct().OrderBy(e => e).ToListAsync();
    }

    public async Task<List<StrengthPoint>> GetStrengthHistoryAsync(string exerciseName)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        var logs = await db.ExerciseLogs.Include(e => e.WorkoutSession)
            .Where(e => e.WorkoutSession.OwnerId == ownerId && e.ExerciseName == exerciseName)
            .OrderBy(e => e.WorkoutSession.Date).ToListAsync();
        return logs.GroupBy(e => e.WorkoutSession.Date.Date)
            .Select(g =>
            {
                var best = g.OrderByDescending(x => x.WeightKg).ThenByDescending(x => x.Reps).First();
                return new StrengthPoint(g.Key, best.WeightKg, best.WeightKg * (1 + best.Reps / 30d));
            }).ToList();
    }
}
