namespace ResidentPortal.Models;

public class ResidentFamilyMember
{
    public int Uid { get; set; }

    public int ResidentId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Relationship { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    public string? CNIC { get; set; }

    public string? Phone { get; set; }

    public string? CardNumber { get; set; }

    public DateOnly? CardIssuedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Resident Resident { get; set; } = null!;
}
