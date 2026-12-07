using BulkUp.Data;
using BulkUp.Models;
using Microsoft.EntityFrameworkCore;

namespace BulkUp.Services;

public sealed record MacroTotals(int Calories, double Protein, double Carbs, double Fats);

public sealed class NutritionService(AppDbContext db, CurrentUser currentUser)
{
    public async Task<List<MealLog>> GetMealsAsync(DateTime date)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        return await db.MealLogs.Where(m => m.OwnerId == ownerId && m.Date.Date == date.Date)
            .OrderBy(m => m.Category).ToListAsync();
    }

    public async Task<MacroTotals> GetTotalsAsync(DateTime date)
    {
        var meals = await GetMealsAsync(date);
        return new MacroTotals(meals.Sum(m => m.Calories), meals.Sum(m => m.ProteinG), meals.Sum(m => m.CarbsG), meals.Sum(m => m.FatsG));
    }

    public async Task SaveMealAsync(MealLog meal)
    {
        meal.OwnerId = await currentUser.GetRequiredIdAsync();
        meal.Date = meal.Date.Date;
        db.MealLogs.Add(meal);
        await db.SaveChangesAsync();
    }

    public async Task UpdateMealAsync(MealLog meal)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        var existing = await db.MealLogs.FirstOrDefaultAsync(m => m.Id == meal.Id && m.OwnerId == ownerId);
        if (existing is null) return;
        existing.Date = meal.Date.Date;
        existing.MealName = meal.MealName.Trim();
        existing.Category = meal.Category;
        existing.Calories = meal.Calories;
        existing.ProteinG = meal.ProteinG;
        existing.CarbsG = meal.CarbsG;
        existing.FatsG = meal.FatsG;
        await db.SaveChangesAsync();
    }

    public async Task DeleteMealAsync(int id)
    {
        var ownerId = await currentUser.GetRequiredIdAsync();
        var meal = await db.MealLogs.FirstOrDefaultAsync(m => m.Id == id && m.OwnerId == ownerId);
        if (meal is null) return;
        db.MealLogs.Remove(meal);
        await db.SaveChangesAsync();
    }
}
