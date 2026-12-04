namespace ResidentPortal.Models;

public class Resident
{
    public int Uid { get; set; }

    public string ResidentName { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    /// <summary>External Property Management System customer key (staff-entered).</summary>
    public string CustomerId { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string? Email { get; set; }

    public string? Mobile { get; set; }

    public string? Mobile2 { get; set; }

    public string? UnitNo { get; set; }

    public string? Street { get; set; }

    public string? Tower { get; set; }

    public string? Floor { get; set; }

    public string? Block { get; set; }

    public string Occupancy { get; set; } = "Residing";

    public string ResidencyType { get; set; } = "Owner";

    public DateOnly? MoveInDate { get; set; }

    public string? OwnerName { get; set; }

    public string? OwnerContact { get; set; }

    public DateOnly? LeaseEndDate { get; set; }

    public string Status { get; set; } = "Active";

    public bool IsActive { get; set; }

    public bool MustChangePassword { get; set; }

    public string? SecurityStamp { get; set; }

    public int FailedLoginAttempts { get; set; }

    public DateTime? LockoutEndUtc { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<VisitorRequest> VisitorRequests { get; set; } = new List<VisitorRequest>();

    public ICollection<ResidentFamilyMember> FamilyMembers { get; set; } = new List<ResidentFamilyMember>();
}
