namespace ResidentPortal.Models;

public static class DueBillNames
{
    public const string Electricity = "Electricity";
    public const string Maintenance = "Maintenance";
    public const string Gas = "Gas";
    public const string CableNet = "Cable Net";
    public const string Services = "Services";
    public const string Water = "Water";
    public const string Grocery = "Grocery";

    public static readonly IReadOnlyList<string> All =
    [
        Electricity, Maintenance, Gas, CableNet, Services, Water, Grocery
    ];
}

public static class DueBillStatuses
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";

    public static readonly IReadOnlyList<string> All = [Active, Inactive];
}

/// <summary>
/// Recurring monthly due-bill template for a resident.
/// Monthly payment bills are generated from active rows.
/// </summary>
public class ResidentDueBill
{
    public int Uid { get; set; }

    public int ResidentId { get; set; }

    public string BillName { get; set; } = string.Empty;

    public decimal BillAmount { get; set; }

    public decimal BillDiscount { get; set; }

    public decimal BillTotal { get; set; }

    public string Status { get; set; } = DueBillStatuses.Active;

    public DateTime CreatedOn { get; set; }

    public string? CreatedBy { get; set; }

    public DateTime? UpdatedOn { get; set; }

    public string? UpdatedBy { get; set; }

    public Resident Resident { get; set; } = null!;
}
