using System.ComponentModel.DataAnnotations;

namespace ResidentPortal.Models;

public static class MaintenanceBillBranding
{
    public const string AppName = "RIS";
    public const string CommunityName = "Resident Portal";
    public const string BillTitle = "Maintenance Bill";
    public const string BillerLine = "Management Office";
    public const string PayAtLine = "Pay at the management office counter or via your community's designated bank account.";
    public const string BankAccountLine = "Bank account: to be configured per client";
    public const string Footer = "This is a computer-generated bill and does not require a signature.";

    public static readonly IReadOnlyList<string> Instructions =
    [
        "Please pay your maintenance bill on or before the due date to avoid the late payment charge.",
        "Keep the payment receipt as proof of payment. Bills paid after the due date include the late payment charge.",
        "Unpaid amounts are carried forward as arrears on the next bill.",
        "For any billing query please contact the management office."
    ];
}

public sealed record BillHistoryRow(DateOnly Month, decimal Billed, decimal Paid);

public class MaintenanceBillPrintModel
{
    public MaintenanceBill Bill { get; set; } = null!;

    public string ResidentName { get; set; } = string.Empty;

    public string CustomerId { get; set; } = string.Empty;

    public string? ResidentNo { get; set; }

    public string? UnitNo { get; set; }

    public string? Tower { get; set; }

    public string? Block { get; set; }

    public string? Floor { get; set; }

    public string? Street { get; set; }

    public IReadOnlyList<BillHistoryRow> History { get; set; } = [];

    /// <summary>Link target for the toolbar "Back" button.</summary>
    public string BackUrl { get; set; } = "/";

    /// <summary>Staff-only: show Mark Paid / Delete on the opened bill (not on the list grid).</summary>
    public bool ShowStaffActions { get; set; }

    public bool CanCollect { get; set; }

    public bool CanManage { get; set; }

    public string? MarkPaidUrl { get; set; }

    public string? DeleteUrl { get; set; }
}

public class GenerateBillsViewModel : IValidatableObject
{
    /// <summary>Bill month as posted by an HTML month input, "yyyy-MM".</summary>
    [Required(ErrorMessage = "Choose the bill month.")]
    public string? BillMonth { get; set; }

    [Required(ErrorMessage = "Enter the maintenance amount.")]
    [Range(1, 10_000_000, ErrorMessage = "Amount must be greater than zero.")]
    public decimal? Amount { get; set; }

    [Required(ErrorMessage = "Choose the issue date.")]
    public DateOnly? IssueDate { get; set; }

    [Required(ErrorMessage = "Choose the due date.")]
    public DateOnly? DueDate { get; set; }

    [Range(0, 100, ErrorMessage = "Late charge must be between 0 and 100 percent.")]
    public decimal? LateChargePercent { get; set; } = 10m;

    public int ActiveResidentCount { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (IssueDate.HasValue && DueDate.HasValue && DueDate.Value < IssueDate.Value)
            yield return new ValidationResult("Due date cannot be before the issue date.", [nameof(DueDate)]);
    }
}

public class BillListItem
{
    public int Id { get; set; }

    public string ReferenceNo { get; set; } = string.Empty;

    public DateOnly BillMonth { get; set; }

    public string BillName { get; set; } = DueBillNames.Maintenance;

    public int ResidentId { get; set; }

    public string ResidentName { get; set; } = string.Empty;

    public string? ResidentNo { get; set; }

    public string? Tower { get; set; }

    public string? UnitNo { get; set; }

    public DateOnly DueDate { get; set; }

    public decimal Amount { get; set; }

    public decimal TotalWithinDue { get; set; }

    public decimal TotalAfterDue { get; set; }

    public string Status { get; set; } = BillStatuses.Unpaid;

    public decimal? PaidAmount { get; set; }

    public DateOnly? PaidAt { get; set; }
}

public class BillListViewModel
{
    public IReadOnlyList<BillListItem> Bills { get; set; } = [];

    public IReadOnlyList<string> Towers { get; set; } = [];

    public IReadOnlyList<DateOnly> Months { get; set; } = [];

    public string? Month { get; set; }

    public string? StatusFilter { get; set; }

    public string? TowerFilter { get; set; }

    public string? SearchQuery { get; set; }

    /// <summary>Due-bill type filter, e.g. Electricity / Maintenance.</summary>
    public string BillNameFilter { get; set; } = DueBillNames.Maintenance;

    /// <summary>Controller action that owns this list (Electricity, Index, …).</summary>
    public string ListAction { get; set; } = "Index";

    public string PageTitle { get; set; } = "Maintenance Bills";

    public string PageSubtitle { get; set; } = "Generated maintenance bills for residents.";

    public int BillCount { get; set; }

    public decimal TotalBilled { get; set; }

    public decimal TotalCollected { get; set; }

    public decimal TotalOutstanding { get; set; }

    public bool Truncated { get; set; }

    public bool CanManage { get; set; }

    public bool CanCollect { get; set; }
}

public class MarkPaidViewModel
{
    public int Id { get; set; }

    public string ReferenceNo { get; set; } = string.Empty;

    public string ResidentName { get; set; } = string.Empty;

    public string? ResidentNo { get; set; }

    public string BillName { get; set; } = DueBillNames.Maintenance;

    public string BillMonthLabel { get; set; } = string.Empty;

    public string? UnitNo { get; set; }

    public string? Tower { get; set; }

    public decimal Amount { get; set; }

    public decimal Arrears { get; set; }

    public decimal LateCharge { get; set; }

    public decimal TotalWithinDue { get; set; }

    public decimal TotalAfterDue { get; set; }

    public DateOnly DueDate { get; set; }

    public decimal PayableNow { get; set; }

    [Required(ErrorMessage = "Enter the amount received.")]
    [Range(0.01, 10_000_000, ErrorMessage = "Amount must be greater than zero.")]
    public decimal? PaidAmount { get; set; }

    [Required(ErrorMessage = "Choose the payment date.")]
    public DateOnly? PaidAt { get; set; }

    [Required(ErrorMessage = "Choose the payment method.")]
    [StringLength(40)]
    public string? PaymentMethod { get; set; }

    [StringLength(300)]
    public string? Remarks { get; set; }
}

public class PayBillMonthRow
{
    public int ResidentId { get; set; }

    public string ResidentName { get; set; } = string.Empty;

    public string? ResidentNo { get; set; }

    public string? UnitNo { get; set; }

    public string? Tower { get; set; }

    public DateOnly BillMonth { get; set; }

    public int BillCount { get; set; }

    public int UnpaidCount { get; set; }

    public decimal TotalPayable { get; set; }

    public DateOnly? EarliestDueDate { get; set; }
}

public class PayBillLineItem
{
    public int Id { get; set; }

    public string BillName { get; set; } = string.Empty;

    public string ReferenceNo { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public decimal Arrears { get; set; }

    public decimal TotalWithinDue { get; set; }

    public decimal TotalAfterDue { get; set; }

    public decimal PayableNow { get; set; }

    public DateOnly DueDate { get; set; }

    public string Status { get; set; } = BillStatuses.Unpaid;
}

public class PayMonthViewModel
{
    public int ResidentId { get; set; }

    public string ResidentName { get; set; } = string.Empty;

    public string? ResidentNo { get; set; }

    public string? UnitNo { get; set; }

    public string? Tower { get; set; }

    public DateOnly BillMonth { get; set; }

    public string BillMonthLabel { get; set; } = string.Empty;

    public string BillMonthKey { get; set; } = string.Empty;

    public IReadOnlyList<PayBillLineItem> Lines { get; set; } = [];

    public decimal TotalPayable { get; set; }

    public int UnpaidCount { get; set; }

    [Required(ErrorMessage = "Enter the amount received.")]
    [Range(0.01, 10_000_000, ErrorMessage = "Amount must be greater than zero.")]
    public decimal? PaidAmount { get; set; }

    [Required(ErrorMessage = "Choose the payment date.")]
    public DateOnly? PaidAt { get; set; }

    [Required(ErrorMessage = "Choose the payment method.")]
    [StringLength(40)]
    public string? PaymentMethod { get; set; }

    [StringLength(300)]
    public string? Remarks { get; set; }
}

public class PayBillsViewModel
{
    public IReadOnlyList<PayBillMonthRow> Rows { get; set; } = [];

    public IReadOnlyList<string> Towers { get; set; } = [];

    public IReadOnlyList<DateOnly> Months { get; set; } = [];

    public string? Month { get; set; }

    public string? StatusFilter { get; set; } = "Unpaid";

    public string? TowerFilter { get; set; }

    public string? SearchQuery { get; set; }

    public int RowCount { get; set; }

    public decimal TotalOutstanding { get; set; }

    public bool Truncated { get; set; }

    public bool CanCollect { get; set; }
}

public class MyBillItem
{
    public int Id { get; set; }

    public DateOnly BillMonth { get; set; }

    public DateOnly DueDate { get; set; }

    public decimal TotalWithinDue { get; set; }

    public decimal TotalAfterDue { get; set; }

    public string Status { get; set; } = BillStatuses.Unpaid;

    public DateOnly? PaidAt { get; set; }
}

public class ResidentCompositeMonthRow
{
    public DateOnly BillMonth { get; set; }

    public int BillCount { get; set; }

    public decimal TotalWithinDue { get; set; }

    public decimal TotalAfterDue { get; set; }

    public int UnpaidCount { get; set; }
}

public class ResidentCompositeBillsViewModel
{
    public IReadOnlyList<ResidentCompositeMonthRow> Months { get; set; } = [];
}

public class CurrentBillSummary
{
    public int Id { get; set; }

    public DateOnly BillMonth { get; set; }

    public DateOnly DueDate { get; set; }

    public decimal TotalWithinDue { get; set; }

    public decimal TotalAfterDue { get; set; }

    public string Status { get; set; } = BillStatuses.Unpaid;
}

public class CollectionRow
{
    public DateOnly PaidAt { get; set; }
    public string ResidentName { get; set; } = string.Empty;
    public string? UnitNo { get; set; }
    public string? Tower { get; set; }
    public string ReferenceNo { get; set; } = string.Empty;
    public DateOnly BillMonth { get; set; }
    public decimal Amount { get; set; }
}

public class OutstandingRow
{
    public string ResidentName { get; set; } = string.Empty;
    public string? UnitNo { get; set; }
    public string? Tower { get; set; }
    public int UnpaidMonths { get; set; }
    public decimal Outstanding { get; set; }
    public DateOnly OldestMonth { get; set; }
}

public class MonthComparisonRow
{
    public DateOnly Month { get; set; }
    public decimal Billed { get; set; }
    public decimal Collected { get; set; }
    public decimal Outstanding { get; set; }
    public decimal CollectionRate { get; set; }
}

public class BillingReportsViewModel
{
    public IReadOnlyList<DateOnly> Months { get; set; } = [];
    public IReadOnlyList<string> Towers { get; set; } = [];
    public string? Month { get; set; }
    public DateOnly? PaidFrom { get; set; }
    public DateOnly? PaidTo { get; set; }
    public string? TowerFilter { get; set; }
    public string ActiveTab { get; set; } = "collection";

    public IReadOnlyList<CollectionRow> Payments { get; set; } = [];
    public decimal PaymentsTotal { get; set; }
    public decimal MonthBilled { get; set; }
    public decimal MonthCollected { get; set; }
    public decimal MonthCollectionRate { get; set; }

    public IReadOnlyList<OutstandingRow> Outstanding { get; set; } = [];
    public decimal OutstandingTotal { get; set; }

    public IReadOnlyList<MonthComparisonRow> Comparison { get; set; } = [];
}

public class PrintBillsCustomerRow
{
    public int ResidentId { get; set; }

    public string CustomerId { get; set; } = string.Empty;

    public string? ResidentNo { get; set; }

    public string ResidentName { get; set; } = string.Empty;

    public string? UnitNo { get; set; }

    public string? Tower { get; set; }

    public int BillCount { get; set; }

    public decimal TotalWithinDue { get; set; }

    public decimal TotalAfterDue { get; set; }

    public int UnpaidCount { get; set; }
}

public class PrintBillsViewModel
{
    public IReadOnlyList<PrintBillsCustomerRow> Customers { get; set; } = [];

    public IReadOnlyList<DateOnly> Months { get; set; } = [];

    public string Month { get; set; } = string.Empty;

    public string MonthLabel { get; set; } = string.Empty;

    public string? SearchQuery { get; set; }

    public string? TowerFilter { get; set; }

    public IReadOnlyList<string> Towers { get; set; } = [];
}

public class CompositeBillLine
{
    public int BillId { get; set; }

    public string BillName { get; set; } = string.Empty;

    public string ReferenceNo { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public decimal Arrears { get; set; }

    public decimal LateCharge { get; set; }

    public decimal TotalWithinDue { get; set; }

    public decimal TotalAfterDue { get; set; }

    public string Status { get; set; } = BillStatuses.Unpaid;

    public DateOnly DueDate { get; set; }
}

public class CompositeBillPrintModel
{
    public int ResidentId { get; set; }

    public string ResidentName { get; set; } = string.Empty;

    public string CustomerId { get; set; } = string.Empty;

    public string? ResidentNo { get; set; }

    public string? UnitNo { get; set; }

    public string? Tower { get; set; }

    public string? Block { get; set; }

    public string? Floor { get; set; }

    public string? Street { get; set; }

    public DateOnly BillMonth { get; set; }

    public DateOnly IssueDate { get; set; }

    public DateOnly DueDate { get; set; }

    public IReadOnlyList<CompositeBillLine> Lines { get; set; } = [];

    public decimal TotalAmount => Lines.Sum(l => l.Amount);

    public decimal TotalArrears => Lines.Sum(l => l.Arrears);

    public decimal TotalWithinDue => Lines.Sum(l => l.TotalWithinDue);

    public decimal TotalAfterDue => Lines.Sum(l => l.TotalAfterDue);

    public decimal TotalLateCharge => Lines.Sum(l => l.LateCharge);
}

public class CompositeBillsPrintPageModel
{
    public IReadOnlyList<CompositeBillPrintModel> Bills { get; set; } = [];

    public string MonthLabel { get; set; } = string.Empty;

    public string BackUrl { get; set; } = "/";
}
