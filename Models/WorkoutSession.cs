using System.ComponentModel.DataAnnotations;

namespace BulkUp.Models;

public sealed class WorkoutSession
{
    public int Id { get; set; }
    public string? OwnerId { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
    public int DurationMinutes { get; set; }
    public string? Notes { get; set; }
    public string? RoutineName { get; set; }
    public List<ExerciseLog> ExerciseLogs { get; set; } = [];
}

public sealed class ExerciseLog
{
    public int Id { get; set; }
    public int WorkoutSessionId { get; set; }
    public WorkoutSession WorkoutSession { get; set; } = null!;

    [Required, StringLength(80)]
    public string ExerciseName { get; set; } = "";

    public int SetNumber { get; set; }
    public double WeightKg { get; set; }
    public int Reps { get; set; }
    public double? RPE { get; set; }
    public bool IsPersonalRecord { get; set; }
}
