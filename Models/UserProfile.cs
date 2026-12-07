using System.ComponentModel.DataAnnotations;

namespace BulkUp.Models;

public sealed class UserProfile
{
    public int Id { get; set; }
    public string? OwnerId { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = "Alex Morgan";

    [Range(30, 300)]
    public double CurrentWeightKg { get; set; } = 72;

    [Range(30, 300)]
    public double TargetWeightKg { get; set; } = 78;

    [Range(100, 250)]
    public double HeightCm { get; set; } = 178;

    [Range(16, 100)]
    public int Age { get; set; } = 24;

    [Range(1000, 8000)]
    public int DailyCalorieGoal { get; set; } = 3000;

    [Range(30, 500)]
    public int DailyProteinGoalG { get; set; } = 150;

    [Range(30, 800)]
    public int DailyCarbsGoalG { get; set; } = 350;

    [Range(20, 300)]
    public int DailyFatsGoalG { get; set; } = 85;
}
