namespace ResidentPortal.Models;

public class Resident
{
    public int Uid { get; set; }

    public string ResidentName { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    /// <summary>External Property Management System customer key (staff-entered).</summary>
    public string CustomerId { get; set; } = string.Empty;

    /// <summary>Public resident number used on due bills (e.g. BAK1235).</summary>
    public string? ResidentNo { get; set; }

    public string PasswordHash { get; set; } = string.Empty;

    public string? Email { get; set; }

    public string? Mobile { get; set; }

    public string? Mobile2 { get; set; }

    public string? UnitNo { get; set; }

    public string? Street { get; set; }

    public string? Tower { get; set; }

    /// <summary>Property zone from AppSettings ConfigKey = Zone (e.g. Plaza-1).</summary>
    public string? PropertyZone { get; set; }

    public string? Floor { get; set; }

    public string? Block { get; set; }

    public string Occupancy { get; set; } = "Residing";

    public string ResidencyType { get; set; } = "Owner";

    public DateOnly? MoveInDate { get; set; }

    public string? OwnerName { get; set; }

    public string? OwnerContact { get; set; }

    public DateOnly? LeaseEndDate { get; set; }

    public string Status { get; set; } = "Active";

    /// <summary>Fixed monthly maintenance amount used when generating bills for this resident.</summary>
    public decimal? FixedBillingAmount { get; set; }

    /// <summary>Whether this resident is included in normal billing cycles.</summary>
    public string BillingStatus { get; set; } = ResidentBillingStatuses.Active;

    public bool IsActive { get; set; }

    public bool MustChangePassword { get; set; }

    public string? SecurityStamp { get; set; }

    public int FailedLoginAttempts { get; set; }

    public DateTime? LockoutEndUtc { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<VisitorRequest> VisitorRequests { get; set; } = new List<VisitorRequest>();

    public ICollection<ResidentFamilyMember> FamilyMembers { get; set; } = new List<ResidentFamilyMember>();

    public ICollection<ResidentDueBill> DueBills { get; set; } = new List<ResidentDueBill>();
}
