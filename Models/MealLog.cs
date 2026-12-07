using System.ComponentModel.DataAnnotations;

namespace BulkUp.Models;

public enum MealCategory
{
    Breakfast,
    Lunch,
    Dinner,
    PreWorkout,
    PostWorkout,
    Snack
}

public sealed class MealLog
{
    public int Id { get; set; }
    public string? OwnerId { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;

    [Required, StringLength(100)]
    public string MealName { get; set; } = "";

    public MealCategory Category { get; set; } = MealCategory.Snack;
    [Range(0, 5000)] public int Calories { get; set; }
    [Range(0, 500)] public double ProteinG { get; set; }
    [Range(0, 1000)] public double CarbsG { get; set; }
    [Range(0, 500)] public double FatsG { get; set; }
}
