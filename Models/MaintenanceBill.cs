namespace ResidentPortal.Models;

public static class BillStatuses
{
    public const string Unpaid = "Unpaid";
    public const string Paid = "Paid";
}

/// <summary>One monthly maintenance bill for one resident. BillMonth is always the first day of the month.</summary>
public class MaintenanceBill
{
    public int Id { get; set; }

    public int ResidentId { get; set; }

    public DateOnly BillMonth { get; set; }

    public string ReferenceNo { get; set; } = string.Empty;

    public DateOnly IssueDate { get; set; }

    public DateOnly DueDate { get; set; }

    public decimal Amount { get; set; }

    public decimal Arrears { get; set; }

    public decimal LateCharge { get; set; }

    public decimal TotalWithinDue { get; set; }

    public decimal TotalAfterDue { get; set; }

    public string Status { get; set; } = BillStatuses.Unpaid;

    public decimal? PaidAmount { get; set; }

    public DateOnly? PaidAt { get; set; }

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
}
