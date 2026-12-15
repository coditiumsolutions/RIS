using System.ComponentModel.DataAnnotations;

namespace ResidentPortal.Models;

public class ResidentListViewModel
{
    public IReadOnlyList<ResidentListItem> Residents { get; set; } = [];
    public int TotalCount { get; set; }
    public int ActiveCount { get; set; }
    public string? SearchQuery { get; set; }
    public string? OccupancyFilter { get; set; }
    public string? ResidencyTypeFilter { get; set; }
    public string? ZoneFilter { get; set; }
    public IReadOnlyList<string> ZoneOptions { get; set; } = [];
}

public class ResidentListItem
{
    public int Uid { get; set; }
    public string ResidentName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string? ResidentNo { get; set; }
    public string? Email { get; set; }
    public string? Mobile { get; set; }
    public string? UnitNo { get; set; }
    public string? Tower { get; set; }
    public string? Block { get; set; }
    public string? PropertyZone { get; set; }
    public string Occupancy { get; set; } = string.Empty;
    public string ResidencyType { get; set; } = string.Empty;
    public int FamilyMemberCount { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateResidentViewModel
{
    [Required(ErrorMessage = "Resident name is required.")]
    [StringLength(150, ErrorMessage = "Name cannot exceed 150 characters.")]
    [Display(Name = "Full Name")]
    public string ResidentName { get; set; } = string.Empty;

    /// <summary>Optional on create UI — defaults to Resident No when blank.</summary>
    [StringLength(50, ErrorMessage = "Customer ID cannot exceed 50 characters.")]
    [RegularExpression(@"^([A-Za-z0-9_-]+)?$", ErrorMessage = "Customer ID can only contain letters, numbers, hyphens, and underscores.")]
    [Display(Name = "Customer ID")]
    public string? CustomerId { get; set; }

    [StringLength(50, ErrorMessage = "Resident No cannot exceed 50 characters.")]
    [RegularExpression(@"^[A-Za-z0-9_-]*$", ErrorMessage = "Resident No can only contain letters, numbers, hyphens, and underscores.")]
    [Display(Name = "Resident No")]
    public string? ResidentNo { get; set; }

    [Required(ErrorMessage = "Username is required.")]
    [StringLength(100, ErrorMessage = "Username cannot exceed 100 characters.")]
    [RegularExpression(@"^[a-zA-Z0-9._-]+$", ErrorMessage = "Username can only contain letters, numbers, dots, underscores, and hyphens.")]
    [Display(Name = "Username")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(200, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
    [DataType(DataType.Password)]
    [Display(Name = "Initial Password")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirm password is required.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Invalid email address.")]
    [StringLength(256, ErrorMessage = "Email cannot exceed 256 characters.")]
    [Display(Name = "Email (Optional)")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Mobile number is required.")]
    [StringLength(30, ErrorMessage = "Mobile cannot exceed 30 characters.")]
    [PakistaniMobile]
    [Display(Name = "Mobile")]
    public string? Mobile { get; set; }

    [StringLength(30, ErrorMessage = "Mobile 2 cannot exceed 30 characters.")]
    [PakistaniMobile]
    [Display(Name = "Mobile 2 (Optional)")]
    public string? Mobile2 { get; set; }

    [StringLength(50, ErrorMessage = "Unit number cannot exceed 50 characters.")]
    [Display(Name = "Unit No")]
    public string? UnitNo { get; set; }

    [StringLength(150, ErrorMessage = "Street cannot exceed 150 characters.")]
    [Display(Name = "Street")]
    public string? Street { get; set; }

    [StringLength(50, ErrorMessage = "Tower cannot exceed 50 characters.")]
    [Display(Name = "Tower")]
    public string? Tower { get; set; }

    [StringLength(50, ErrorMessage = "Property Zone cannot exceed 50 characters.")]
    [Display(Name = "Property Zone")]
    public string? PropertyZone { get; set; }

    [StringLength(20, ErrorMessage = "Floor cannot exceed 20 characters.")]
    [Display(Name = "Floor")]
    public string? Floor { get; set; }

    [StringLength(50, ErrorMessage = "Block cannot exceed 50 characters.")]
    [Display(Name = "Block")]
    public string? Block { get; set; }


    [DataType(DataType.Date)]
    [Display(Name = "Move-in Date")]
    public DateOnly? MoveInDate { get; set; }

    [StringLength(150, ErrorMessage = "Owner name cannot exceed 150 characters.")]
    [Display(Name = "Owner Name")]
    public string? OwnerName { get; set; }

    [StringLength(256, ErrorMessage = "Owner contact cannot exceed 256 characters.")]
    [Display(Name = "Owner Contact")]
    public string? OwnerContact { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Lease End Date")]
    public DateOnly? LeaseEndDate { get; set; }

    [Required(ErrorMessage = "Occupancy is required.")]
    [AllowedValues(ResidentOccupancies.Residing, ResidentOccupancies.Vacant, ErrorMessage = "Occupancy must be Residing or Vacant.")]
    [Display(Name = "Occupancy")]
    public string Occupancy { get; set; } = ResidentOccupancies.Residing;

    [Required(ErrorMessage = "Residency type is required.")]
    [AllowedValues(ResidentResidencyTypes.Owner, ResidentResidencyTypes.Tenant, ErrorMessage = "Residency type must be Owner or Tenant.")]
    [Display(Name = "Residency Type")]
    public string ResidencyType { get; set; } = ResidentResidencyTypes.Owner;

    [Display(Name = "Status")]
    public string Status { get; set; } = "Active";

    /// <summary>Options from AppSettings ConfigKey = Zone.</summary>
    public IReadOnlyList<string> ZoneOptions { get; set; } = [];
}

public class EditResidentViewModel
{
    public int Uid { get; set; }

    [Required(ErrorMessage = "Resident name is required.")]
    [StringLength(150, ErrorMessage = "Name cannot exceed 150 characters.")]
    [Display(Name = "Full Name")]
    public string ResidentName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Customer ID is required.")]
    [StringLength(50, ErrorMessage = "Customer ID cannot exceed 50 characters.")]
    [RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage = "Customer ID can only contain letters, numbers, hyphens, and underscores.")]
    [Display(Name = "Customer ID")]
    public string CustomerId { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Resident No cannot exceed 50 characters.")]
    [RegularExpression(@"^[A-Za-z0-9_-]*$", ErrorMessage = "Resident No can only contain letters, numbers, hyphens, and underscores.")]
    [Display(Name = "Resident No")]
    public string? ResidentNo { get; set; }

    [Required(ErrorMessage = "Username is required.")]
    [StringLength(100, ErrorMessage = "Username cannot exceed 100 characters.")]
    [Display(Name = "Username")]
    public string Username { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Invalid email address.")]
    [StringLength(256, ErrorMessage = "Email cannot exceed 256 characters.")]
    [Display(Name = "Email (Optional)")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Mobile number is required.")]
    [StringLength(30, ErrorMessage = "Mobile cannot exceed 30 characters.")]
    [PakistaniMobile]
    [Display(Name = "Mobile")]
    public string? Mobile { get; set; }

    [StringLength(30, ErrorMessage = "Mobile 2 cannot exceed 30 characters.")]
    [PakistaniMobile]
    [Display(Name = "Mobile 2 (Optional)")]
    public string? Mobile2 { get; set; }

    [StringLength(50, ErrorMessage = "Unit number cannot exceed 50 characters.")]
    [Display(Name = "Unit No")]
    public string? UnitNo { get; set; }

    [StringLength(150, ErrorMessage = "Street cannot exceed 150 characters.")]
    [Display(Name = "Street")]
    public string? Street { get; set; }

    [StringLength(50, ErrorMessage = "Tower cannot exceed 50 characters.")]
    [Display(Name = "Tower")]
    public string? Tower { get; set; }

    [StringLength(50, ErrorMessage = "Property Zone cannot exceed 50 characters.")]
    [Display(Name = "Property Zone")]
    public string? PropertyZone { get; set; }

    [StringLength(20, ErrorMessage = "Floor cannot exceed 20 characters.")]
    [Display(Name = "Floor")]
    public string? Floor { get; set; }

    [StringLength(50, ErrorMessage = "Block cannot exceed 50 characters.")]
    [Display(Name = "Block")]
    public string? Block { get; set; }


    [DataType(DataType.Date)]
    [Display(Name = "Move-in Date")]
    public DateOnly? MoveInDate { get; set; }

    [StringLength(150, ErrorMessage = "Owner name cannot exceed 150 characters.")]
    [Display(Name = "Owner Name")]
    public string? OwnerName { get; set; }

    [StringLength(256, ErrorMessage = "Owner contact cannot exceed 256 characters.")]
    [Display(Name = "Owner Contact")]
    public string? OwnerContact { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Lease End Date")]
    public DateOnly? LeaseEndDate { get; set; }

    [Required(ErrorMessage = "Occupancy is required.")]
    [AllowedValues(ResidentOccupancies.Residing, ResidentOccupancies.Vacant, ErrorMessage = "Occupancy must be Residing or Vacant.")]
    [Display(Name = "Occupancy")]
    public string Occupancy { get; set; } = ResidentOccupancies.Residing;

    [Required(ErrorMessage = "Residency type is required.")]
    [AllowedValues(ResidentResidencyTypes.Owner, ResidentResidencyTypes.Tenant, ErrorMessage = "Residency type must be Owner or Tenant.")]
    [Display(Name = "Residency Type")]
    public string ResidencyType { get; set; } = ResidentResidencyTypes.Owner;

    [Display(Name = "Status")]
    public string Status { get; set; } = "Active";

    [Display(Name = "Account Active")]
    public bool IsActive { get; set; }

    /// <summary>Options from AppSettings ConfigKey = Zone.</summary>
    public IReadOnlyList<string> ZoneOptions { get; set; } = [];

    [Range(0, 10_000_000, ErrorMessage = "Fixed billing amount must be zero or greater.")]
    [Display(Name = "Fixed Billing Amount")]
    public decimal? FixedBillingAmount { get; set; }

    [Required(ErrorMessage = "Billing status is required.")]
    [AllowedValues(
        ResidentBillingStatuses.Active,
        ResidentBillingStatuses.Suspended,
        ResidentBillingStatuses.Exempt,
        ErrorMessage = "Billing status must be Active, Suspended, or Exempt.")]
    [Display(Name = "Bill Status")]
    public string BillingStatus { get; set; } = ResidentBillingStatuses.Active;

    public int FamilyMemberCount { get; set; }

    public IReadOnlyList<ResidentFamilyMemberListItem> FamilyMembers { get; set; } = [];

    public IReadOnlyList<ResidentBillSummaryItem> RecentBills { get; set; } = [];

    public IReadOnlyList<ResidentDueBillListItem> DueBills { get; set; } = [];

    /// <summary>Active edit tab: details, family, or billing.</summary>
    public string ActiveTab { get; set; } = "details";
}

public class ResidentDueBillListItem
{
    public int Uid { get; set; }
    public string BillName { get; set; } = string.Empty;
    public decimal BillAmount { get; set; }
    public decimal BillDiscount { get; set; }
    public decimal BillTotal { get; set; }
    public string Status { get; set; } = DueBillStatuses.Active;
    public DateTime CreatedOn { get; set; }
    public string? CreatedBy { get; set; }

    public static ResidentDueBillListItem FromEntity(ResidentDueBill bill) => new()
    {
        Uid = bill.Uid,
        BillName = bill.BillName,
        BillAmount = bill.BillAmount,
        BillDiscount = bill.BillDiscount,
        BillTotal = bill.BillTotal,
        Status = bill.Status,
        CreatedOn = bill.CreatedOn,
        CreatedBy = bill.CreatedBy
    };
}

public class ResidentDueBillFormModel
{
    public int Uid { get; set; }

    public int ResidentId { get; set; }

    public string ResidentName { get; set; } = string.Empty;

    public string? ResidentNo { get; set; }

    [Required(ErrorMessage = "Bill name is required.")]
    [Display(Name = "Bill Name")]
    public string BillName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bill amount is required.")]
    [Range(0, 10_000_000, ErrorMessage = "Bill amount must be zero or greater.")]
    [Display(Name = "Bill Amount")]
    public decimal? BillAmount { get; set; }

    [Range(0, 10_000_000, ErrorMessage = "Discount must be zero or greater.")]
    [Display(Name = "Bill Discount")]
    public decimal? BillDiscount { get; set; }

    [Display(Name = "Total Bill")]
    public decimal BillTotal { get; set; }

    [Required(ErrorMessage = "Status is required.")]
    [AllowedValues(DueBillStatuses.Active, DueBillStatuses.Inactive, ErrorMessage = "Status must be Active or Inactive.")]
    [Display(Name = "Status")]
    public string Status { get; set; } = DueBillStatuses.Active;

    [Display(Name = "Created On")]
    public DateTime? CreatedOn { get; set; }

    [Display(Name = "Created By")]
    public string? CreatedBy { get; set; }
}

public class ResetResidentPasswordViewModel
{
    public int Uid { get; set; }
    public string ResidentName { get; set; } = string.Empty;

    [Required(ErrorMessage = "New password is required.")]
    [StringLength(200, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
    [DataType(DataType.Password)]
    [Display(Name = "New Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirm password is required.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Display(Name = "Require password change on next login")]
    public bool MustChangePassword { get; set; } = true;
}

public static class ResidentStatuses
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";
    public const string Suspended = "Suspended";

    public static readonly IReadOnlyList<string> All = new[] { Active, Inactive, Suspended };
}

public static class ResidentOccupancies
{
    public const string Residing = "Residing";
    public const string Vacant = "Vacant";

    public static readonly IReadOnlyList<string> All = new[] { Residing, Vacant };
}

public static class ResidentResidencyTypes
{
    public const string Owner = "Owner";
    public const string Tenant = "Tenant";

    public static readonly IReadOnlyList<string> All = new[] { Owner, Tenant };
}

public static class ResidentBillingStatuses
{
    public const string Active = "Active";
    public const string Suspended = "Suspended";
    public const string Exempt = "Exempt";

    public static readonly IReadOnlyList<string> All = new[] { Active, Suspended, Exempt };
}

public class ResidentBillSummaryItem
{
    public int Id { get; set; }
    public string? ResidentNo { get; set; }
    public DateOnly BillMonth { get; set; }
    public int BillingYear { get; set; }
    public int BillingMonthNumber { get; set; }
    public string BillName { get; set; } = DueBillNames.Maintenance;
    public string ReferenceNo { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateOnly DueDate { get; set; }
    public DateOnly? PaidAt { get; set; }
    public DateOnly IssueDate { get; set; }
}

public class GenerateResidentBillsViewModel
{
    public string BillingMonth { get; set; } = string.Empty;

    public DateOnly? IssueDate { get; set; }

    public DateOnly? DueDate { get; set; }

    public decimal? LateChargePercent { get; set; }

    public string? SearchQuery { get; set; }

    public IReadOnlyList<GenerateResidentBillRow> Residents { get; set; } = [];

    /// <summary>Must be a mutable list for form model binding of checkbox values.</summary>
    public List<int> SelectedResidentIds { get; set; } = [];

    public int? LastGeneratedCount { get; set; }
}

public class GenerateResidentBillRow
{
    public int ResidentId { get; set; }
    public string ResidentName { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string? ResidentNo { get; set; }
    public string? UnitNo { get; set; }
    public string? Tower { get; set; }
    public string BillingStatus { get; set; } = ResidentBillingStatuses.Active;
    public int ActiveDueBillCount { get; set; }
    public decimal ActiveDueBillTotal { get; set; }
    public string DueBillSummary { get; set; } = string.Empty;
    public int AlreadyGeneratedCount { get; set; }
    public bool CanGenerate => ActiveDueBillCount > 0
        && !string.Equals(BillingStatus, ResidentBillingStatuses.Exempt, StringComparison.OrdinalIgnoreCase)
        && AlreadyGeneratedCount < ActiveDueBillCount;
}

public class ResidentFamilyMemberListItem
{
    public int Uid { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Relationship { get; set; } = string.Empty;
    public string? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? CNIC { get; set; }
    public string? Phone { get; set; }
    public string? CardNumber { get; set; }
    public DateOnly? CardIssuedAt { get; set; }

    public static ResidentFamilyMemberListItem FromEntity(ResidentFamilyMember member) => new()
    {
        Uid = member.Uid,
        FullName = member.FullName,
        Relationship = member.Relationship,
        Gender = member.Gender,
        DateOfBirth = member.DateOfBirth,
        CNIC = member.CNIC,
        Phone = member.Phone,
        CardNumber = member.CardNumber,
        CardIssuedAt = member.CardIssuedAt
    };
}

public class FamilyMemberFormModel
{
    public int Uid { get; set; }

    public int ResidentId { get; set; }

    public string ResidentName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(150, ErrorMessage = "Name cannot exceed 150 characters.")]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Relationship is required.")]
    [AllowedValues(
        FamilyRelationships.Spouse, FamilyRelationships.Son, FamilyRelationships.Daughter,
        FamilyRelationships.Father, FamilyRelationships.Mother, FamilyRelationships.Brother,
        FamilyRelationships.Sister, FamilyRelationships.Other,
        ErrorMessage = "Select a valid relationship.")]
    [Display(Name = "Relationship")]
    public string Relationship { get; set; } = string.Empty;

    [Display(Name = "Gender (Optional)")]
    public string? Gender { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Date of Birth")]
    public DateOnly? DateOfBirth { get; set; }

    [StringLength(30, ErrorMessage = "CNIC cannot exceed 30 characters.")]
    [Cnic]
    [Display(Name = "CNIC / B-Form (Optional)")]
    public string? CNIC { get; set; }

    [StringLength(30, ErrorMessage = "Phone cannot exceed 30 characters.")]
    [PakistaniMobile]
    [Display(Name = "Phone (Optional)")]
    public string? Phone { get; set; }

    [StringLength(50, ErrorMessage = "Card number cannot exceed 50 characters.")]
    [Display(Name = "Card Number")]
    public string? CardNumber { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Card Issued")]
    public DateOnly? CardIssuedAt { get; set; }
}

public static class FamilyRelationships
{
    public const string Spouse = "Spouse";
    public const string Son = "Son";
    public const string Daughter = "Daughter";
    public const string Father = "Father";
    public const string Mother = "Mother";
    public const string Brother = "Brother";
    public const string Sister = "Sister";
    public const string Other = "Other";

    public static readonly IReadOnlyList<string> All = new[]
    {
        Spouse, Son, Daughter, Father, Mother, Brother, Sister, Other
    };
}

public static class FamilyGenders
{
    public const string Male = "Male";
    public const string Female = "Female";
    public const string Other = "Other";

    public static readonly IReadOnlyList<string> All = new[] { Male, Female, Other };
}
