using ResidentPortal.Models;
using ResidentPortal.Security;
using ResidentPortal.Services;

namespace ResidentPortal.Tests;

public class MaintenanceBillCalculatorTests
{
    [Fact]
    public void ApplyAmounts_computes_late_charge_and_totals()
    {
        var bill = new MaintenanceBill();
        MaintenanceBillCalculator.ApplyAmounts(bill, 9500m, 0m, 10m);

        Assert.Equal(950m, bill.LateCharge);
        Assert.Equal(9500m, bill.TotalWithinDue);
        Assert.Equal(10450m, bill.TotalAfterDue);
    }

    [Fact]
    public void ApplyAmounts_adds_arrears_to_both_totals()
    {
        var bill = new MaintenanceBill();
        MaintenanceBillCalculator.ApplyAmounts(bill, 9500m, 19000m, 10m);

        Assert.Equal(28500m, bill.TotalWithinDue);
        Assert.Equal(29450m, bill.TotalAfterDue);
    }

    [Fact]
    public void Zero_percent_late_charge_means_equal_totals()
    {
        var bill = new MaintenanceBill();
        MaintenanceBillCalculator.ApplyAmounts(bill, 5000m, 0m, 0m);

        Assert.Equal(0m, bill.LateCharge);
        Assert.Equal(bill.TotalWithinDue, bill.TotalAfterDue);
    }

    [Fact]
    public void DefaultDueDate_is_tenth_of_following_month()
    {
        Assert.Equal(new DateOnly(2026, 12, 10), MaintenanceBillCalculator.DefaultDueDate(new DateOnly(2026, 11, 1)));
        Assert.Equal(new DateOnly(2027, 1, 10), MaintenanceBillCalculator.DefaultDueDate(new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public void ReferenceNo_uses_customer_id_month_and_bill_name()
    {
        Assert.Equal("RIS-DEMO-RES-002-202611-Maintenance", MaintenanceBillCalculator.ReferenceNo("DEMO-RES-002", new DateOnly(2026, 11, 1)));
        Assert.Equal("RIS-AB12-202601-Electricity", MaintenanceBillCalculator.ReferenceNo("AB 12!", new DateOnly(2026, 1, 1), "Electricity"));
    }

    [Fact]
    public void Overdue_only_applies_to_unpaid_bills_past_due()
    {
        var bill = new MaintenanceBill { DueDate = new DateOnly(2026, 12, 10), Status = BillStatuses.Unpaid, TotalWithinDue = 100, TotalAfterDue = 110 };
        Assert.False(bill.IsOverdue(new DateOnly(2026, 12, 10)));
        Assert.True(bill.IsOverdue(new DateOnly(2026, 12, 11)));
        Assert.Equal(110m, bill.PayableNow(new DateOnly(2026, 12, 11)));
        bill.Status = BillStatuses.Paid;
        Assert.False(bill.IsOverdue(new DateOnly(2026, 12, 11)));
        Assert.Equal("Paid", bill.DisplayStatus(new DateOnly(2026, 12, 11)));
    }

    [Fact]
    public void Billing_permissions_admin_manages_receptionist_views_and_collects()
    {
        var admin = StaffPermissions.ForRole(PortalRoles.Admin);
        var reception = StaffPermissions.ForRole(PortalRoles.Receptionist);

        Assert.Contains(StaffPermissions.BillingManage, admin);
        Assert.Contains(StaffPermissions.BillingView, reception);
        Assert.Contains(StaffPermissions.BillingCollect, reception);
        Assert.DoesNotContain(StaffPermissions.BillingManage, reception);
    }

    [Theory]
    [InlineData(199500, 28500, 14.3)]
    [InlineData(9500, 9500, 100.0)]
    [InlineData(0, 0, 0)]
    [InlineData(100, 0, 0)]
    public void CollectionRate_is_percent_of_billed(double billed, double collected, double expected)
    {
        Assert.Equal((decimal)expected, MaintenanceBillCalculator.CollectionRate((decimal)billed, (decimal)collected));
    }

    [Fact]
    public void TryParseMonth_reads_yyyy_MM_as_first_of_month()
    {
        Assert.True(MaintenanceBillCalculator.TryParseMonth("2026-11", out var month));
        Assert.Equal(new DateOnly(2026, 11, 1), month);
        Assert.False(MaintenanceBillCalculator.TryParseMonth("11/2026", out _));
        Assert.False(MaintenanceBillCalculator.TryParseMonth("", out _));
    }
}
