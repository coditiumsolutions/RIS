using System.ComponentModel.DataAnnotations;

namespace ResidentPortal.Models;

public class UnitListViewModel
{
    public IReadOnlyList<PlazaUnit> Units { get; set; } = [];
    public IReadOnlyList<string> ZoneOptions { get; set; } = [];
    public string? StatusFilter { get; set; }
    public string? ZoneFilter { get; set; }
    public string? SearchQuery { get; set; }
    public int VacantCount { get; set; }
    public int RentedCount { get; set; }
    public int SoldCount { get; set; }
    public int UnderConstructionCount { get; set; }
    public int ReservedCount { get; set; }
}

public class UnitEditViewModel
{
    public int Id { get; set; }

    [Required, StringLength(40)]
    [Display(Name = "Unit code")]
    public string UnitCode { get; set; } = string.Empty;

    [StringLength(50)]
    [Display(Name = "Plaza / zone")]
    public string? PropertyZone { get; set; }

    [StringLength(20)]
    public string? Floor { get; set; }

    [StringLength(50)]
    public string? Block { get; set; }

    [Required, StringLength(50)]
    [Display(Name = "Unit no")]
    public string UnitNo { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Unit type")]
    public string UnitType { get; set; } = PlazaUnitTypes.Shop;

    [Display(Name = "Area (sq ft)")]
    public decimal? AreaSqFt { get; set; }

    [Required]
    public string Status { get; set; } = PlazaUnitStatuses.Vacant;

    [StringLength(150)]
    [Display(Name = "Owner name")]
    public string? OwnerName { get; set; }

    [StringLength(50)]
    [Display(Name = "Owner contact")]
    public string? OwnerContact { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public IReadOnlyList<string> ZoneOptions { get; set; } = [];
}

public class TenantListItem
{
    public int Id { get; set; }
    public string TenantCode { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Mobile { get; set; }
    public int ActiveLeaseCount { get; set; }
    public decimal Outstanding { get; set; }
    public bool HasPortalLogin { get; set; }
}

public class TenantEditViewModel
{
    public int Id { get; set; }

    [Required, StringLength(40)]
    [Display(Name = "Tenant code")]
    public string TenantCode { get; set; } = string.Empty;

    [Required]
    public string Kind { get; set; } = PlazaTenantKinds.Person;

    [Required, StringLength(150)]
    [Display(Name = "Display name")]
    public string DisplayName { get; set; } = string.Empty;

    [StringLength(150)]
    [Display(Name = "Business / shop name")]
    public string? BusinessName { get; set; }

    [StringLength(150)]
    [Display(Name = "Contact person")]
    public string? ContactName { get; set; }

    [StringLength(50)]
    [Display(Name = "CNIC / NTN")]
    public string? IdentityNo { get; set; }

    [EmailAddress, StringLength(256)]
    public string? Email { get; set; }

    [StringLength(30)]
    public string? Mobile { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    [Display(Name = "Link existing portal account")]
    public int? ResidentId { get; set; }

    [Display(Name = "Create portal login")]
    public bool CreatePortalLogin { get; set; }

    [StringLength(100)]
    public string? Username { get; set; }

    [StringLength(100)]
    [DataType(DataType.Password)]
    public string? Password { get; set; }

    public IReadOnlyList<ResidentLookupItem> ResidentOptions { get; set; } = [];
}

public class LeaseEditViewModel
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Unit")]
    public int UnitId { get; set; }

    [Required]
    [Display(Name = "Tenant")]
    public int TenantId { get; set; }

    [Required]
    [Display(Name = "Start date")]
    public DateOnly StartDate { get; set; }

    [Display(Name = "End date")]
    public DateOnly? EndDate { get; set; }

    [Required]
    [Range(0, 99999999)]
    [Display(Name = "Monthly rent")]
    public decimal MonthlyRent { get; set; }

    [Range(1, 28)]
    [Display(Name = "Due day")]
    public int DueDay { get; set; } = 10;

    [Required]
    [Range(0.01, 99999999)]
    [Display(Name = "Security deposit")]
    public decimal SecurityDepositAmount { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public IReadOnlyList<PlazaUnit> UnitOptions { get; set; } = [];
    public IReadOnlyList<PlazaTenant> TenantOptions { get; set; } = [];
}

public class RentDashboardViewModel
{
    public string? Month { get; set; }
    public string? StatusFilter { get; set; }
    public string? SearchQuery { get; set; }
    public IReadOnlyList<RentChargeListItem> Charges { get; set; } = [];
    public decimal TotalBilled { get; set; }
    public decimal TotalCollected { get; set; }
    public decimal TotalOutstanding { get; set; }
    public int RentedUnitCount { get; set; }
    public bool CanManage { get; set; }
    public bool CanCollect { get; set; }
}

public class RentChargeListItem
{
    public int Id { get; set; }
    public string ReferenceNo { get; set; } = string.Empty;
    public DateOnly ChargeMonth { get; set; }
    public string UnitCode { get; set; } = string.Empty;
    public string TenantName { get; set; } = string.Empty;
    public int TenantId { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal TotalDue { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal Balance { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class RentCollectViewModel
{
    public int TenantId { get; set; }
    public string TenantName { get; set; } = string.Empty;
    public decimal Outstanding { get; set; }
    public IReadOnlyList<RentChargeListItem> OpenCharges { get; set; } = [];

    [Required]
    [Range(0.01, 99999999)]
    public decimal Amount { get; set; }

    [Required]
    [Display(Name = "Payment date")]
    public DateOnly PaidAt { get; set; }

    [Required]
    [Display(Name = "Payment method")]
    public string PaymentMethod { get; set; } = PaymentMethods.Cash;

    [StringLength(300)]
    public string? Remarks { get; set; }
}

public class DepositCollectViewModel
{
    public int LeaseId { get; set; }
    public string UnitCode { get; set; } = string.Empty;
    public string TenantName { get; set; } = string.Empty;
    public decimal RequiredAmount { get; set; }
    public decimal HeldAmount { get; set; }

    [Required]
    public string EntryType { get; set; } = DepositEntryTypes.Received;

    [Required]
    [Range(0.01, 99999999)]
    public decimal Amount { get; set; }

    [Required]
    public DateOnly EntryDate { get; set; }

    public string? PaymentMethod { get; set; } = PaymentMethods.Cash;

    [StringLength(300)]
    public string? Remarks { get; set; }
}

public class RentReceiptViewModel
{
    public string ReceiptNo { get; set; } = string.Empty;
    public DateOnly PaidAt { get; set; }
    public string TenantName { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = string.Empty;
    public string? Remarks { get; set; }
    public string? CollectedBy { get; set; }
    public decimal TotalAmount { get; set; }
    public IReadOnlyList<RentReceiptLine> Lines { get; set; } = [];
}

public class RentReceiptLine
{
    public string ReferenceNo { get; set; } = string.Empty;
    public string UnitCode { get; set; } = string.Empty;
    public DateOnly ChargeMonth { get; set; }
    public decimal Amount { get; set; }
}

public class MyRentViewModel
{
    public string? TenantName { get; set; }
    public decimal Outstanding { get; set; }
    public decimal DepositHeld { get; set; }
    public IReadOnlyList<MyRentLeaseItem> Leases { get; set; } = [];
    public IReadOnlyList<RentChargeListItem> Charges { get; set; } = [];
    public IReadOnlyList<MyRentPaymentItem> Payments { get; set; } = [];
}

public class MyRentLeaseItem
{
    public string UnitCode { get; set; } = string.Empty;
    public string? PropertyZone { get; set; }
    public decimal MonthlyRent { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public decimal SecurityDepositAmount { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class MyRentPaymentItem
{
    public string ReceiptNo { get; set; } = string.Empty;
    public DateOnly PaidAt { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
}

public sealed record RentAllocation(int ChargeId, decimal Amount);
