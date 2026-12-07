using BulkUp.Data;
using Microsoft.EntityFrameworkCore;

namespace BulkUp.Services;

public sealed class AccountDataProvisioner(AppDbContext db)
{
    public async Task EnsureProvisionedAsync(string userId, string name)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var hasAssignedData =
            await db.UserProfiles.AnyAsync(p => p.OwnerId != null) ||
            await db.WorkoutRoutines.AnyAsync(r => r.OwnerId != null) ||
            await db.WorkoutSessions.AnyAsync(s => s.OwnerId != null) ||
            await db.MealLogs.AnyAsync(m => m.OwnerId != null) ||
            await db.BodyWeightLogs.AnyAsync(w => w.OwnerId != null);

        if (!hasAssignedData)
        {
            await db.WorkoutRoutines.Where(r => r.OwnerId == null)
                .ExecuteUpdateAsync(update => update.SetProperty(r => r.OwnerId, userId));
            await db.WorkoutSessions.Where(s => s.OwnerId == null)
                .ExecuteUpdateAsync(update => update.SetProperty(s => s.OwnerId, userId));
            await db.MealLogs.Where(m => m.OwnerId == null)
                .ExecuteUpdateAsync(update => update.SetProperty(m => m.OwnerId, userId));
            await db.BodyWeightLogs.Where(w => w.OwnerId == null)
                .ExecuteUpdateAsync(update => update.SetProperty(w => w.OwnerId, userId));

            var legacyProfile = await db.UserProfiles.Where(p => p.OwnerId == null)
                .OrderBy(p => p.Id).FirstOrDefaultAsync();
            if (legacyProfile is not null)
            {
                legacyProfile.OwnerId = userId;
                legacyProfile.Name = name;
                await db.SaveChangesAsync();
            }
        }

        await DatabaseSeeder.SeedAsync(db, userId, name);
        await transaction.CommitAsync();
    }
}
