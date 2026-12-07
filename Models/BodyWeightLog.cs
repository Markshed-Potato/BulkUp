using System.ComponentModel.DataAnnotations;

namespace BulkUp.Models;

public sealed class BodyWeightLog
{
    public int Id { get; set; }
    public string? OwnerId { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    [Range(30, 300)] public double WeightKg { get; set; }
}
