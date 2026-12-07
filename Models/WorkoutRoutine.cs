using System.ComponentModel.DataAnnotations;

namespace BulkUp.Models;

public sealed class WorkoutRoutine
{
    public int Id { get; set; }
    public string? OwnerId { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = "";

    [StringLength(30)]
    public string SplitDay { get; set; } = "Any day";

    public bool IsCustom { get; set; }
    public List<RoutineExercise> Exercises { get; set; } = [];
}

public sealed class RoutineExercise
{
    public int Id { get; set; }
    public int WorkoutRoutineId { get; set; }
    public WorkoutRoutine WorkoutRoutine { get; set; } = null!;

    [Required, StringLength(80)]
    public string ExerciseName { get; set; } = "";

    [StringLength(30)]
    public string MuscleGroup { get; set; } = "Chest";

    [Range(1, 20)]
    public int TargetSets { get; set; } = 3;

    [Range(1, 100)]
    public int MinReps { get; set; } = 8;

    [Range(1, 100)]
    public int MaxReps { get; set; } = 12;

    public int SortOrder { get; set; }
}
