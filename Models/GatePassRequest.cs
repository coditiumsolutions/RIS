namespace ResidentPortal.Models;

public static class GatePassStatuses
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Declined = "Declined";
    public const string Cancelled = "Cancelled";
    public const string Expired = "Expired";

    public static readonly IReadOnlyList<string> All =
        [Pending, Approved, Declined, Cancelled, Expired];

    public static string Display(string status) => status switch
    {
        Pending => "Pending",
        Approved => "Approved",
        Declined => "Declined",
        Cancelled => "Cancelled",
        Expired => "Expired",
        _ => status
    };

    public static string Effective(string status, DateOnly validTo, DateOnly today) =>
        string.Equals(status, Approved, StringComparison.OrdinalIgnoreCase) && validTo < today
            ? Expired
            : status;
}

public class GatePassRequest
{
    public int Uid { get; set; }

    public int ResidentId { get; set; }

    public string Purpose { get; set; } = string.Empty;

    public string? VehicleRegistrationNo { get; set; }

    public DateOnly ValidFromDate { get; set; }

    public DateOnly ValidToDate { get; set; }

    public int NumberOfPersons { get; set; } = 1;

    public string Status { get; set; } = GatePassStatuses.Pending;

    public string? ResidentNotes { get; set; }

    public string? StaffNotes { get; set; }

    public string? DeclineReason { get; set; }

    public string? PassCode { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }

    public string? ReviewedBy { get; set; }

    public string? CreatedBy { get; set; }

    public Resident Resident { get; set; } = null!;
}
