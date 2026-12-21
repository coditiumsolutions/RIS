namespace ResidentPortal.Models;

public static class PlazaUnitStatuses
{
    public const string Vacant = "Vacant";
    public const string Rented = "Rented";
    public const string Sold = "Sold";
    public const string UnderConstruction = "UnderConstruction";
    public const string Reserved = "Reserved";

    public static readonly IReadOnlyList<string> All =
    [
        Vacant, Rented, Sold, UnderConstruction, Reserved
    ];

    public static string Label(string status) => status switch
    {
        UnderConstruction => "Under Construction",
        _ => status
    };
}

public static class PlazaUnitTypes
{
    public const string Shop = "Shop";
    public const string Office = "Office";
    public const string Kiosk = "Kiosk";
    public const string Other = "Other";

    public static readonly IReadOnlyList<string> All = [Shop, Office, Kiosk, Other];
}

public static class PlazaTenantKinds
{
    public const string Person = "Person";
    public const string Business = "Business";

    public static readonly IReadOnlyList<string> All = [Person, Business];
}

public static class LeaseStatuses
{
    public const string Active = "Active";
    public const string Ended = "Ended";
}

public static class RentChargeStatuses
{
    public const string Unpaid = "Unpaid";
    public const string Partial = "Partial";
    public const string Paid = "Paid";
}

public static class DepositEntryTypes
{
    public const string Received = "Received";
    public const string Refunded = "Refunded";
}

public class PlazaUnit
{
    public int Id { get; set; }
    public string UnitCode { get; set; } = string.Empty;
    public string? PropertyZone { get; set; }
    public string? Floor { get; set; }
    public string? Block { get; set; }
    public string UnitNo { get; set; } = string.Empty;
    public string UnitType { get; set; } = PlazaUnitTypes.Shop;
    public decimal? AreaSqFt { get; set; }
    public string Status { get; set; } = PlazaUnitStatuses.Vacant;
    public string? OwnerName { get; set; }
    public string? OwnerContact { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    public ICollection<PlazaLease> Leases { get; set; } = new List<PlazaLease>();
}

public class PlazaTenant
{
    public int Id { get; set; }
    public string TenantCode { get; set; } = string.Empty;
    public string Kind { get; set; } = PlazaTenantKinds.Person;
    public string DisplayName { get; set; } = string.Empty;
    public string? BusinessName { get; set; }
    public string? ContactName { get; set; }
    public string? IdentityNo { get; set; }
    public string? Email { get; set; }
    public string? Mobile { get; set; }
    public int? ResidentId { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    public Resident? Resident { get; set; }
    public ICollection<PlazaLease> Leases { get; set; } = new List<PlazaLease>();
}

public class PlazaLease
{
    public int Id { get; set; }
    public int UnitId { get; set; }
    public int TenantId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public decimal MonthlyRent { get; set; }
    public int DueDay { get; set; } = 10;
    public decimal SecurityDepositAmount { get; set; }
    public string Status { get; set; } = LeaseStatuses.Active;
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? EndedAt { get; set; }

    public PlazaUnit Unit { get; set; } = null!;
    public PlazaTenant Tenant { get; set; } = null!;
    public ICollection<RentCharge> Charges { get; set; } = new List<RentCharge>();
    public ICollection<SecurityDepositEntry> DepositEntries { get; set; } = new List<SecurityDepositEntry>();
}

public class RentCharge
{
    public int Id { get; set; }
    public int LeaseId { get; set; }
    public int UnitId { get; set; }
    public int TenantId { get; set; }
    public DateOnly ChargeMonth { get; set; }
    public string ReferenceNo { get; set; } = string.Empty;
    public decimal RentAmount { get; set; }
    public decimal LateFee { get; set; }
    public decimal TotalDue { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal Balance { get; set; }
    public DateOnly DueDate { get; set; }
    public string Status { get; set; } = RentChargeStatuses.Unpaid;
    public DateTime CreatedAt { get; set; }

    public PlazaLease Lease { get; set; } = null!;
    public PlazaUnit Unit { get; set; } = null!;
    public PlazaTenant Tenant { get; set; } = null!;
    public ICollection<RentPayment> Payments { get; set; } = new List<RentPayment>();
}

public class RentPayment
{
    public int Id { get; set; }
    public int ChargeId { get; set; }
    public int TenantId { get; set; }
    public string ReceiptNo { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateOnly PaidAt { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public string? Remarks { get; set; }
    public string? CollectedBy { get; set; }
    public DateTime CreatedAt { get; set; }

    public RentCharge Charge { get; set; } = null!;
    public PlazaTenant Tenant { get; set; } = null!;
}

public class SecurityDepositEntry
{
    public int Id { get; set; }
    public int LeaseId { get; set; }
    public string EntryType { get; set; } = DepositEntryTypes.Received;
    public decimal Amount { get; set; }
    public DateOnly EntryDate { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Remarks { get; set; }
    public string? RecordedBy { get; set; }
    public DateTime CreatedAt { get; set; }

    public PlazaLease Lease { get; set; } = null!;
}
