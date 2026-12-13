namespace ResidentPortal.Models;

/// <summary>
/// Singleton operator billing parameters used when generating payment bills from resident due bills.
/// Row Id is always 1.
/// </summary>
public class OperatorBillingProfile
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    /// <summary>First day of the billing month being generated (e.g. 2026-11-01 for November).</summary>
    public DateOnly BillingMonth { get; set; }

    public DateOnly IssueDate { get; set; }

    public DateOnly DueDate { get; set; }

    public decimal LateChargePercent { get; set; } = 10m;

    public DateTime UpdatedAt { get; set; }

    public string? UpdatedBy { get; set; }
}
