namespace ResidentPortal.Models;

public static class BillStatuses
{
    public const string Unpaid = "Unpaid";
    public const string Paid = "Paid";
}

public static class PaymentMethods
{
    public const string Cash = "Cash";
    public const string BankTransfer = "Bank Transfer";
    public const string Cheque = "Cheque";
    public const string Card = "Card";
    public const string Online = "Online";
    public const string Other = "Other";

    public static readonly IReadOnlyList<string> All =
    [
        Cash, BankTransfer, Cheque, Card, Online, Other
    ];
}

/// <summary>
/// One payment bill row in dbo.Bills for a resident and bill type (Maintenance, Electricity, …).
/// BillMonth is always the first day of the billing month; BillingYear / BillingMonthNumber mirror it.
/// </summary>
public class MaintenanceBill
{
    public int Id { get; set; }

    public int ResidentId { get; set; }

    /// <summary>Resident number snapshot at generation time.</summary>
    public string? ResidentNo { get; set; }

    public DateOnly BillMonth { get; set; }

    public int BillingYear { get; set; }

    /// <summary>Calendar month 1–12 for the billing period.</summary>
    public int BillingMonthNumber { get; set; }

    /// <summary>Bill type label, usually matching <see cref="ResidentDueBill.BillName"/>.</summary>
    public string BillName { get; set; } = DueBillNames.Maintenance;

    /// <summary>Source due-bill template when generated from resident due bills.</summary>
    public int? DueBillId { get; set; }

    public string ReferenceNo { get; set; } = string.Empty;

    /// <summary>Generation / issue date from Billing Setup.</summary>
    public DateOnly IssueDate { get; set; }

    public DateOnly DueDate { get; set; }

    public decimal Amount { get; set; }

    public decimal Arrears { get; set; }

    public decimal LateCharge { get; set; }

    public decimal TotalWithinDue { get; set; }

    public decimal TotalAfterDue { get; set; }

    /// <summary>Payment status: Unpaid or Paid.</summary>
    public string Status { get; set; } = BillStatuses.Unpaid;

    public decimal? PaidAmount { get; set; }

    /// <summary>Payment date when marked paid.</summary>
    public DateOnly? PaidAt { get; set; }

    /// <summary>How the payment was received (Cash, Bank Transfer, …).</summary>
    public string? PaymentMethod { get; set; }

    public string? PaidRemarks { get; set; }

    public DateTime CreatedAt { get; set; }

    public string? CreatedBy { get; set; }

    public Resident Resident { get; set; } = null!;

    public bool IsPaid => string.Equals(Status, BillStatuses.Paid, StringComparison.Ordinal);

    public bool IsOverdue(DateOnly today) => !IsPaid && today > DueDate;

    /// <summary>Amount currently payable: the after-due total once the due date has passed.</summary>
    public decimal PayableNow(DateOnly today) => today > DueDate ? TotalAfterDue : TotalWithinDue;

    /// <summary>Display status: Paid, Overdue (unpaid past due date) or Unpaid.</summary>
    public string DisplayStatus(DateOnly today) => IsPaid ? BillStatuses.Paid : IsOverdue(today) ? "Overdue" : BillStatuses.Unpaid;

    public void ApplyBillingPeriod(DateOnly billMonth)
    {
        var month = new DateOnly(billMonth.Year, billMonth.Month, 1);
        BillMonth = month;
        BillingYear = month.Year;
        BillingMonthNumber = month.Month;
    }
}
