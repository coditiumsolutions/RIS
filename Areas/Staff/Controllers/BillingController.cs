using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Models;
using ResidentPortal.Security;
using ResidentPortal.Services;

namespace ResidentPortal.Areas.Staff.Controllers;

/// <summary>Staff-side Maintenance Billing: list, bulk generate, print, mark paid, delete (unpaid only).</summary>
[Area("Staff")]
[Authorize(Policy = AuthPolicies.StaffOnly, AuthenticationSchemes = AuthSchemes.Staff)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class BillingController : Controller
{
    private const int MaxRows = 300;

    private readonly ApplicationDbContext _db;
    private readonly MaintenanceBillService _bills;
    private readonly AuditLogger _audit;
    private readonly BusinessTimeZone _timeZone;

    public BillingController(
        ApplicationDbContext db,
        MaintenanceBillService bills,
        AuditLogger audit,
        BusinessTimeZone timeZone)
    {
        _db = db;
        _bills = bills;
        _audit = audit;
        _timeZone = timeZone;
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public Task<IActionResult> Electricity(string? month, string? status, string? tower, string? q, CancellationToken cancellationToken) =>
        ListByBillNameAsync(DueBillNames.Electricity, nameof(Electricity), month, status, tower, q, cancellationToken);

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public Task<IActionResult> CableNet(string? month, string? status, string? tower, string? q, CancellationToken cancellationToken) =>
        ListByBillNameAsync(DueBillNames.CableNet, nameof(CableNet), month, status, tower, q, cancellationToken);

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public Task<IActionResult> Services(string? month, string? status, string? tower, string? q, CancellationToken cancellationToken) =>
        ListByBillNameAsync(DueBillNames.Services, nameof(Services), month, status, tower, q, cancellationToken);

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public Task<IActionResult> Water(string? month, string? status, string? tower, string? q, CancellationToken cancellationToken) =>
        ListByBillNameAsync(DueBillNames.Water, nameof(Water), month, status, tower, q, cancellationToken);

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public Task<IActionResult> Grocery(string? month, string? status, string? tower, string? q, CancellationToken cancellationToken) =>
        ListByBillNameAsync(DueBillNames.Grocery, nameof(Grocery), month, status, tower, q, cancellationToken);

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public Task<IActionResult> Index(string? month, string? status, string? tower, string? q, CancellationToken cancellationToken) =>
        ListByBillNameAsync(DueBillNames.Maintenance, nameof(Index), month, status, tower, q, cancellationToken);

    private async Task<IActionResult> ListByBillNameAsync(
        string billName,
        string listAction,
        string? month,
        string? status,
        string? tower,
        string? q,
        CancellationToken cancellationToken)
    {
        var query = _db.MaintenanceBills.AsNoTracking()
            .Where(b => b.BillName == billName);

        if (TryParseMonth(month, out var monthStart))
            query = query.Where(b => b.BillMonth == monthStart);

        var today = _timeZone.Today;
        if (string.Equals(status, BillStatuses.Paid, StringComparison.OrdinalIgnoreCase))
            query = query.Where(b => b.Status == BillStatuses.Paid);
        else if (string.Equals(status, BillStatuses.Unpaid, StringComparison.OrdinalIgnoreCase))
            query = query.Where(b => b.Status == BillStatuses.Unpaid);
        else if (string.Equals(status, "Overdue", StringComparison.OrdinalIgnoreCase))
            query = query.Where(b => b.Status == BillStatuses.Unpaid && b.DueDate < today);

        if (!string.IsNullOrWhiteSpace(tower))
            query = query.Where(b => b.Resident.Tower == tower);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(b =>
                b.Resident.ResidentName.ToLower().Contains(term) ||
                (b.Resident.ResidentNo != null && b.Resident.ResidentNo.ToLower().Contains(term)) ||
                b.Resident.CustomerId.ToLower().Contains(term));
        }

        var totals = await query
            .GroupBy(b => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Billed = g.Sum(b => b.Amount),
                Collected = g.Where(b => b.Status == BillStatuses.Paid).Sum(b => b.PaidAmount ?? b.Amount),
                Outstanding = g.Where(b => b.Status == BillStatuses.Unpaid).Sum(b => b.Amount)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var rows = await query
            .OrderByDescending(b => b.BillMonth)
            .ThenBy(b => b.Resident.Tower)
            .ThenBy(b => b.Resident.UnitNo)
            .Take(MaxRows)
            .Select(b => new BillListItem
            {
                Id = b.Id,
                ReferenceNo = b.ReferenceNo,
                BillMonth = b.BillMonth,
                BillName = b.BillName,
                ResidentId = b.ResidentId,
                ResidentName = b.Resident.ResidentName,
                ResidentNo = b.ResidentNo ?? b.Resident.ResidentNo ?? b.Resident.CustomerId,
                Tower = b.Resident.Tower,
                UnitNo = b.Resident.UnitNo,
                DueDate = b.DueDate,
                Amount = b.Amount,
                TotalWithinDue = b.TotalWithinDue,
                TotalAfterDue = b.TotalAfterDue,
                Status = b.Status,
                PaidAmount = b.PaidAmount,
                PaidAt = b.PaidAt
            })
            .ToListAsync(cancellationToken);

        var months = await _db.MaintenanceBills.AsNoTracking()
            .Where(b => b.BillName == billName)
            .Select(b => b.BillMonth).Distinct().OrderByDescending(m => m).ToListAsync(cancellationToken);
        var towers = await _db.Residents.AsNoTracking()
            .Where(r => r.Tower != null && r.Tower != "")
            .Select(r => r.Tower!).Distinct().OrderBy(t => t).ToListAsync(cancellationToken);

        ViewData["Title"] = $"{billName} Bills";
        ViewData["BillingListAction"] = listAction;
        return View("Index", new BillListViewModel
        {
            Bills = rows,
            Months = months,
            Towers = towers,
            Month = month,
            StatusFilter = status,
            TowerFilter = tower,
            SearchQuery = q,
            BillNameFilter = billName,
            ListAction = listAction,
            PageTitle = $"{billName} Bills",
            PageSubtitle = $"Generated {billName.ToLowerInvariant()} bills from resident due bills.",
            BillCount = totals?.Count ?? 0,
            TotalBilled = totals?.Billed ?? 0,
            TotalCollected = totals?.Collected ?? 0,
            TotalOutstanding = totals?.Outstanding ?? 0,
            Truncated = (totals?.Count ?? 0) > rows.Count,
            CanManage = User.HasPermission(StaffPermissions.BillingManage),
            CanCollect = User.HasPermission(StaffPermissions.BillingCollect)
        });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingManage)]
    public async Task<IActionResult> Generate(CancellationToken cancellationToken)
    {
        // Default: bill the current month, issued on the 1st, due on the 10th of the following month.
        var today = _timeZone.Today;
        var month = new DateOnly(today.Year, today.Month, 1);
        var model = new GenerateBillsViewModel
        {
            BillMonth = month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            IssueDate = month,
            DueDate = MaintenanceBillCalculator.DefaultDueDate(month),
            LateChargePercent = MaintenanceBillCalculator.DefaultLateChargePercent
        };
        model.ActiveResidentCount = await _db.Residents.CountAsync(r => r.IsActive, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.BillingManage)]
    public async Task<IActionResult> Generate(GenerateBillsViewModel model, CancellationToken cancellationToken)
    {
        model.ActiveResidentCount = await _db.Residents.CountAsync(r => r.IsActive, cancellationToken);

        if (!TryParseMonth(model.BillMonth, out var month))
            ModelState.AddModelError(nameof(model.BillMonth), "Choose a valid bill month.");

        if (!ModelState.IsValid)
            return View(model);

        var request = new BillGenerationRequest(
            month,
            decimal.Round(model.Amount!.Value, 2),
            model.IssueDate!.Value,
            model.DueDate!.Value,
            model.LateChargePercent ?? 0m,
            User.Identity?.Name);

        var result = await _bills.GenerateAsync(request, cancellationToken);

        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Generated maintenance bills for {month:MMM yyyy}: {result.Created} created, {result.Skipped} skipped (amount {request.Amount:0.##})",
            cancellationToken);

        TempData["Success"] = result.Created == 0
            ? $"No new bills were created for {month:MMMM yyyy}: all {result.Skipped} active residents already have a bill for that month."
            : $"Generated {result.Created} bills for {month:MMMM yyyy}"
              + (result.Skipped > 0 ? $"; skipped {result.Skipped} residents who already had one." : ".");
        return RedirectToAction(nameof(Index), new { month = month.ToString("yyyy-MM", CultureInfo.InvariantCulture) });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public async Task<IActionResult> Print(int id, CancellationToken cancellationToken)
    {
        var model = await _bills.BuildPrintModelAsync(id, null, cancellationToken);
        if (model is null)
            return NotFound();

        model.BackUrl = Url.Action(ActionForBillName(model.Bill.BillName), "Billing", new { area = "Staff", month = model.Bill.BillMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture) }) ?? "/";
        model.ShowStaffActions = true;
        model.CanCollect = User.HasPermission(StaffPermissions.BillingCollect);
        model.CanManage = User.HasPermission(StaffPermissions.BillingManage);
        model.MarkPaidUrl = Url.Action(nameof(MarkPaid), "Billing", new { area = "Staff", id = model.Bill.Id });
        model.DeleteUrl = Url.Action(nameof(Delete), "Billing", new { area = "Staff", id = model.Bill.Id });
        return View(model);
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public async Task<IActionResult> PrintBills(string? month, string? tower, string? q, CancellationToken cancellationToken)
    {
        var profile = await _bills.GetOrCreateOperatorProfileAsync(cancellationToken);
        var billMonth = TryParseMonth(month, out var parsedMonth) ? parsedMonth : profile.BillingMonth;

        var query = _db.MaintenanceBills.AsNoTracking()
            .Where(b => b.BillMonth == billMonth);

        if (!string.IsNullOrWhiteSpace(tower))
            query = query.Where(b => b.Resident.Tower == tower);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(b =>
                b.Resident.ResidentName.ToLower().Contains(term) ||
                (b.Resident.ResidentNo != null && b.Resident.ResidentNo.ToLower().Contains(term)) ||
                b.Resident.CustomerId.ToLower().Contains(term));
        }

        var customers = await query
            .GroupBy(b => new
            {
                b.ResidentId,
                b.Resident.CustomerId,
                b.Resident.ResidentNo,
                b.Resident.ResidentName,
                b.Resident.UnitNo,
                b.Resident.Tower
            })
            .Select(g => new PrintBillsCustomerRow
            {
                ResidentId = g.Key.ResidentId,
                CustomerId = g.Key.CustomerId,
                ResidentNo = g.Key.ResidentNo,
                ResidentName = g.Key.ResidentName,
                UnitNo = g.Key.UnitNo,
                Tower = g.Key.Tower,
                BillCount = g.Count(),
                TotalWithinDue = g.Sum(b => b.TotalWithinDue),
                TotalAfterDue = g.Sum(b => b.TotalAfterDue),
                UnpaidCount = g.Count(b => b.Status == BillStatuses.Unpaid)
            })
            .OrderBy(c => c.Tower)
            .ThenBy(c => c.UnitNo)
            .ThenBy(c => c.ResidentName)
            .Take(MaxRows)
            .ToListAsync(cancellationToken);

        var months = await _db.MaintenanceBills.AsNoTracking()
            .Select(b => b.BillMonth).Distinct().OrderByDescending(m => m).ToListAsync(cancellationToken);
        if (months.Count == 0 || !months.Contains(billMonth))
            months = months.Prepend(billMonth).Distinct().OrderByDescending(m => m).ToList();

        var towers = await _db.Residents.AsNoTracking()
            .Where(r => r.Tower != null && r.Tower != "")
            .Select(r => r.Tower!).Distinct().OrderBy(t => t).ToListAsync(cancellationToken);

        ViewData["Title"] = "Print Bills";
        ViewData["BillingTab"] = "print";
        ViewData["BillingListAction"] = "Index";
        return View(new PrintBillsViewModel
        {
            Customers = customers,
            Months = months,
            Month = billMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            MonthLabel = billMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            SearchQuery = q,
            TowerFilter = tower,
            Towers = towers
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public async Task<IActionResult> PrintComposite(string? month, List<int>? selectedResidentIds, CancellationToken cancellationToken)
    {
        if (selectedResidentIds is null || selectedResidentIds.Count == 0)
        {
            TempData["Error"] = "Select at least one customer to print.";
            return RedirectToAction(nameof(PrintBills), new { month });
        }

        var profile = await _bills.GetOrCreateOperatorProfileAsync(cancellationToken);
        var billMonth = TryParseMonth(month, out var parsedMonth) ? parsedMonth : profile.BillingMonth;
        var backUrl = Url.Action(nameof(PrintBills), "Billing", new { area = "Staff", month = billMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture) }) ?? "/";
        var page = await _bills.BuildCompositePrintPageAsync(billMonth, selectedResidentIds, backUrl, cancellationToken);
        if (page.Bills.Count == 0)
        {
            TempData["Error"] = $"No bills found for the selected customers in {billMonth:MMMM yyyy}.";
            return RedirectToAction(nameof(PrintBills), new { month = billMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture) });
        }

        return View("CompositePrint", page);
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public async Task<IActionResult> PrintComposite(int residentId, string? month, CancellationToken cancellationToken)
    {
        var profile = await _bills.GetOrCreateOperatorProfileAsync(cancellationToken);
        var billMonth = TryParseMonth(month, out var parsedMonth) ? parsedMonth : profile.BillingMonth;
        var backUrl = Url.Action(nameof(PrintBills), "Billing", new { area = "Staff", month = billMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture) }) ?? "/";
        var page = await _bills.BuildCompositePrintPageAsync(billMonth, [residentId], backUrl, cancellationToken);
        if (page.Bills.Count == 0)
            return NotFound();

        return View("CompositePrint", page);
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingCollect)]
    public async Task<IActionResult> PayBills(
        string? month,
        string? status,
        string? tower,
        string? q,
        CancellationToken cancellationToken)
    {
        var today = _timeZone.Today;
        // Default to unpaid months so staff land on residents who still need collection.
        var statusFilter = string.IsNullOrWhiteSpace(status) ? "Unpaid" : status.Trim();
        if (string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase))
            statusFilter = string.Empty;

        var query = _db.MaintenanceBills.AsNoTracking().AsQueryable();

        if (TryParseMonth(month, out var monthStart))
            query = query.Where(b => b.BillMonth == monthStart);

        if (!string.IsNullOrWhiteSpace(tower))
            query = query.Where(b => b.Resident.Tower == tower);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(b =>
                b.Resident.ResidentName.ToLower().Contains(term) ||
                (b.Resident.ResidentNo != null && b.Resident.ResidentNo.ToLower().Contains(term)) ||
                (b.ResidentNo != null && b.ResidentNo.ToLower().Contains(term)) ||
                b.Resident.CustomerId.ToLower().Contains(term));
        }

        var grouped = await query
            .GroupBy(b => new
            {
                b.ResidentId,
                b.BillMonth,
                b.Resident.ResidentName,
                ResidentNo = b.ResidentNo ?? b.Resident.ResidentNo ?? b.Resident.CustomerId,
                b.Resident.UnitNo,
                b.Resident.Tower
            })
            .Select(g => new
            {
                g.Key.ResidentId,
                g.Key.BillMonth,
                g.Key.ResidentName,
                g.Key.ResidentNo,
                g.Key.UnitNo,
                g.Key.Tower,
                BillCount = g.Count(),
                UnpaidCount = g.Count(b => b.Status == BillStatuses.Unpaid),
                TotalPayable = g.Where(b => b.Status == BillStatuses.Unpaid)
                    .Sum(b => b.DueDate < today ? b.TotalAfterDue : b.TotalWithinDue),
                EarliestDueDate = g.Where(b => b.Status == BillStatuses.Unpaid)
                    .Select(b => (DateOnly?)b.DueDate)
                    .Min()
            })
            .ToListAsync(cancellationToken);

        if (string.Equals(statusFilter, "Unpaid", StringComparison.OrdinalIgnoreCase))
            grouped = grouped.Where(r => r.UnpaidCount > 0).ToList();
        else if (string.Equals(statusFilter, "Paid", StringComparison.OrdinalIgnoreCase))
            grouped = grouped.Where(r => r.UnpaidCount == 0).ToList();
        else if (string.Equals(statusFilter, "Overdue", StringComparison.OrdinalIgnoreCase))
            grouped = grouped.Where(r => r.UnpaidCount > 0 && r.EarliestDueDate is not null && r.EarliestDueDate < today).ToList();

        var ordered = grouped
            .OrderByDescending(r => r.BillMonth)
            .ThenBy(r => r.Tower)
            .ThenBy(r => r.UnitNo)
            .ThenBy(r => r.ResidentName)
            .ToList();

        var rows = ordered.Take(MaxRows).Select(r => new PayBillMonthRow
        {
            ResidentId = r.ResidentId,
            ResidentName = r.ResidentName,
            ResidentNo = r.ResidentNo,
            UnitNo = r.UnitNo,
            Tower = r.Tower,
            BillMonth = r.BillMonth,
            BillCount = r.BillCount,
            UnpaidCount = r.UnpaidCount,
            TotalPayable = r.TotalPayable,
            EarliestDueDate = r.EarliestDueDate
        }).ToList();

        var months = await _db.MaintenanceBills.AsNoTracking()
            .Select(b => b.BillMonth).Distinct().OrderByDescending(m => m).ToListAsync(cancellationToken);
        var towers = await _db.Residents.AsNoTracking()
            .Where(r => r.Tower != null && r.Tower != "")
            .Select(r => r.Tower!).Distinct().OrderBy(t => t).ToListAsync(cancellationToken);

        ViewData["Title"] = "Pay Bills";
        return View(new PayBillsViewModel
        {
            Rows = rows,
            Months = months,
            Towers = towers,
            Month = month,
            StatusFilter = string.IsNullOrWhiteSpace(statusFilter) ? string.Empty : statusFilter,
            TowerFilter = tower,
            SearchQuery = q,
            RowCount = ordered.Count,
            TotalOutstanding = ordered.Sum(r => r.TotalPayable),
            Truncated = ordered.Count > rows.Count,
            CanCollect = User.HasPermission(StaffPermissions.BillingCollect)
        });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingCollect)]
    public async Task<IActionResult> Pay(int residentId, string? month, CancellationToken cancellationToken)
    {
        if (!TryParseMonth(month, out var billMonth))
            return RedirectToAction(nameof(PayBills));

        var model = await BuildPayMonthAsync(residentId, billMonth, cancellationToken);
        if (model is null)
            return NotFound();

        if (model.UnpaidCount == 0)
        {
            TempData["Success"] = $"All bills for {model.ResidentName} · {model.BillMonthLabel} are already paid.";
            return RedirectToAction(nameof(PayBills), new { month = model.BillMonthKey });
        }

        model.PaidAmount = model.TotalPayable;
        model.PaidAt = _timeZone.Today;
        model.PaymentMethod = PaymentMethods.Cash;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.BillingCollect)]
    public async Task<IActionResult> Pay(int residentId, string? month, PayMonthViewModel model, CancellationToken cancellationToken)
    {
        if (!TryParseMonth(month, out var billMonth))
            return RedirectToAction(nameof(PayBills));

        var unpaid = await _db.MaintenanceBills
            .Include(b => b.Resident)
            .Where(b => b.ResidentId == residentId
                        && b.BillMonth == billMonth
                        && b.Status == BillStatuses.Unpaid)
            .OrderBy(b => b.BillName)
            .ToListAsync(cancellationToken);

        if (unpaid.Count == 0)
        {
            TempData["Success"] = "All bills for this resident and month are already paid.";
            return RedirectToAction(nameof(PayBills), new { month = billMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture) });
        }

        ValidatePaymentMethod(model);
        if (!ModelState.IsValid)
        {
            var again = await BuildPayMonthAsync(residentId, billMonth, cancellationToken);
            if (again is null)
                return NotFound();
            again.PaidAmount = model.PaidAmount;
            again.PaidAt = model.PaidAt;
            again.PaymentMethod = model.PaymentMethod;
            again.Remarks = model.Remarks;
            return View(again);
        }

        var today = _timeZone.Today;
        var received = decimal.Round(model.PaidAmount!.Value, 2);
        var paidAt = model.PaidAt!.Value;
        var method = model.PaymentMethod!.Trim();
        var remarks = string.IsNullOrWhiteSpace(model.Remarks) ? null : model.Remarks.Trim();
        var monthLabel = billMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        var totalDue = unpaid.Sum(b => b.PayableNow(today));
        var residentName = unpaid[0].Resident.ResidentName;

        // One Bill payment: settle every unpaid line for this resident + billing month/year.
        foreach (var bill in unpaid)
        {
            bill.Status = BillStatuses.Paid;
            bill.PaidAmount = bill.PayableNow(today);
            bill.PaidAt = paidAt;
            bill.PaymentMethod = method;
            bill.PaidRemarks = string.Join(" | ", new[]
            {
                remarks,
                $"One Bill payment {monthLabel} (received {received:N0} for {unpaid.Count} bill(s))"
            }.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (bill.PaidRemarks is { Length: > 300 })
                bill.PaidRemarks = bill.PaidRemarks[..300];
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"One Bill payment for {residentName} · {monthLabel}: marked {unpaid.Count} bill(s) paid via {method} (received {received:0.##}, due {totalDue:0.##})",
            cancellationToken);

        TempData["Success"] = $"Payment recorded for {residentName} · {monthLabel}. {unpaid.Count} bill(s) marked paid.";
        return RedirectToAction(nameof(PayBills), new { month = billMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture) });
    }

    private async Task<PayMonthViewModel?> BuildPayMonthAsync(int residentId, DateOnly billMonth, CancellationToken cancellationToken)
    {
        var today = _timeZone.Today;
        var bills = await _db.MaintenanceBills.AsNoTracking()
            .Include(b => b.Resident)
            .Where(b => b.ResidentId == residentId && b.BillMonth == billMonth)
            .ToListAsync(cancellationToken);
        if (bills.Count == 0)
            return null;

        var resident = bills[0].Resident;
        var unpaid = bills.Where(b => !b.IsPaid).ToList();
        var order = DueBillNames.PrintOrder
            .Select((name, index) => (name, index))
            .ToDictionary(x => x.name, x => x.index, StringComparer.OrdinalIgnoreCase);

        var lines = bills
            .OrderBy(b => order.TryGetValue(b.BillName, out var i) ? i : 100)
            .ThenBy(b => b.BillName)
            .Select(b => new PayBillLineItem
            {
                Id = b.Id,
                BillName = b.BillName,
                ReferenceNo = b.ReferenceNo,
                Amount = b.Amount,
                Arrears = b.Arrears,
                TotalWithinDue = b.TotalWithinDue,
                TotalAfterDue = b.TotalAfterDue,
                PayableNow = b.IsPaid ? (b.PaidAmount ?? b.Amount) : b.PayableNow(today),
                DueDate = b.DueDate,
                Status = b.DisplayStatus(today)
            })
            .ToList();

        return new PayMonthViewModel
        {
            ResidentId = residentId,
            ResidentName = resident.ResidentName,
            ResidentNo = bills[0].ResidentNo ?? resident.ResidentNo ?? resident.CustomerId,
            UnitNo = resident.UnitNo,
            Tower = resident.Tower,
            BillMonth = billMonth,
            BillMonthLabel = billMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            BillMonthKey = billMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            Lines = lines,
            TotalPayable = unpaid.Sum(b => b.PayableNow(today)),
            UnpaidCount = unpaid.Count
        };
    }

    private void ValidatePaymentMethod(PayMonthViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.PaymentMethod)
            || !PaymentMethods.All.Contains(model.PaymentMethod.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.PaymentMethod), "Choose a valid payment method.");
            return;
        }

        model.PaymentMethod = PaymentMethods.All.First(m =>
            string.Equals(m, model.PaymentMethod.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingCollect)]
    public async Task<IActionResult> MarkPaid(int id, CancellationToken cancellationToken)
    {
        var bill = await _db.MaintenanceBills.AsNoTracking().Include(b => b.Resident)
            .SingleOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (bill is null)
            return NotFound();
        if (bill.IsPaid)
        {
            TempData["Success"] = $"Bill {bill.ReferenceNo} is already marked paid.";
            return RedirectToBillList(bill);
        }

        var today = _timeZone.Today;
        var model = ToPayBill(bill, today);
        model.PaidAmount = bill.PayableNow(today);
        model.PaidAt = today;
        model.PaymentMethod = PaymentMethods.Cash;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.BillingCollect)]
    public async Task<IActionResult> MarkPaid(int id, MarkPaidViewModel model, CancellationToken cancellationToken)
    {
        var bill = await _db.MaintenanceBills.Include(b => b.Resident)
            .SingleOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (bill is null)
            return NotFound();

        if (bill.IsPaid)
        {
            TempData["Success"] = $"Bill {bill.ReferenceNo} is already marked paid.";
            return RedirectToBillList(bill);
        }

        ValidatePaymentMethod(model);
        if (!ModelState.IsValid)
        {
            var again = ToPayBill(bill, _timeZone.Today);
            again.PaidAmount = model.PaidAmount;
            again.PaidAt = model.PaidAt;
            again.PaymentMethod = model.PaymentMethod;
            again.Remarks = model.Remarks;
            return View(again);
        }

        var result = await ApplyPaymentAsync(bill, model, cancellationToken);
        TempData["Success"] = result.Message;
        return RedirectToBillList(bill);
    }

    private void ValidatePaymentMethod(MarkPaidViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.PaymentMethod)
            || !PaymentMethods.All.Contains(model.PaymentMethod.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.PaymentMethod), "Choose a valid payment method.");
            return;
        }

        model.PaymentMethod = PaymentMethods.All.First(m =>
            string.Equals(m, model.PaymentMethod.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private async Task<(string Message, int SettledEarlier)> ApplyPaymentAsync(
        MaintenanceBill bill,
        MarkPaidViewModel model,
        CancellationToken cancellationToken)
    {
        var received = decimal.Round(model.PaidAmount!.Value, 2);
        var paidAt = model.PaidAt!.Value;
        var method = model.PaymentMethod!.Trim();
        var remarks = string.IsNullOrWhiteSpace(model.Remarks) ? null : model.Remarks.Trim();

        // When the full amount including arrears is received, settle earlier unpaid bills of the same type.
        var earlierUnpaid = await _db.MaintenanceBills
            .Where(b => b.ResidentId == bill.ResidentId
                        && b.BillName == bill.BillName
                        && b.BillMonth < bill.BillMonth
                        && b.Status == BillStatuses.Unpaid)
            .ToListAsync(cancellationToken);
        var arrearsDue = earlierUnpaid.Sum(b => b.Amount);
        var settledArrears = 0m;
        if (earlierUnpaid.Count > 0 && received >= bill.Amount + arrearsDue)
        {
            foreach (var earlier in earlierUnpaid)
            {
                earlier.Status = BillStatuses.Paid;
                earlier.PaidAmount = earlier.Amount;
                earlier.PaidAt = paidAt;
                earlier.PaymentMethod = method;
                earlier.PaidRemarks = $"Settled with bill {bill.ReferenceNo}";
            }
            settledArrears = arrearsDue;
        }

        bill.Status = BillStatuses.Paid;
        bill.PaidAmount = received - settledArrears;
        bill.PaidAt = paidAt;
        bill.PaymentMethod = method;
        bill.PaidRemarks = settledArrears > 0
            ? string.Join(" | ", new[] { remarks, $"Received {received:N0} incl. arrears {settledArrears:N0}" }.Where(x => x != null))
            : remarks;
        if (bill.PaidRemarks is { Length: > 300 })
            bill.PaidRemarks = bill.PaidRemarks[..300];
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Paid bill {bill.ReferenceNo} via {method} (received {received:0.##}{(settledArrears > 0 ? $", settled {earlierUnpaid.Count} earlier bill(s)" : "")}) for {bill.Resident.ResidentName}",
            cancellationToken);

        var message = settledArrears > 0
            ? $"Payment recorded for {bill.ReferenceNo}. {earlierUnpaid.Count} earlier unpaid bill(s) were settled with it."
            : $"Payment recorded for {bill.ReferenceNo}.";
        return (message, earlierUnpaid.Count);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.BillingManage)]
    public async Task<IActionResult> Delete(int id, string? returnUrl, CancellationToken cancellationToken)
    {
        var bill = await _db.MaintenanceBills.Include(b => b.Resident)
            .SingleOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (bill is null)
            return NotFound();

        if (bill.IsPaid)
        {
            TempData["Error"] = "Paid bills cannot be deleted.";
            return RedirectAfterBillDelete(bill, returnUrl);
        }

        var linkedComplaints = await _db.Complaints
            .Where(c => c.ServiceChargesBillId == bill.Id)
            .ToListAsync(cancellationToken);
        foreach (var complaint in linkedComplaints)
            complaint.ServiceChargesBillId = null;

        _db.MaintenanceBills.Remove(bill);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Deleted unpaid bill {bill.ReferenceNo} for {bill.Resident.ResidentName}",
            cancellationToken);

        TempData["Success"] = $"Bill {bill.ReferenceNo} deleted.";
        return RedirectAfterBillDelete(bill, returnUrl);
    }

    private IActionResult RedirectAfterBillDelete(MaintenanceBill bill, string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);
        return RedirectToBillList(bill);
    }

    private RedirectToActionResult RedirectToBillList(MaintenanceBill bill) =>
        RedirectToAction(ActionForBillName(bill.BillName), new { month = bill.BillMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture) });

    private static string ActionForBillName(string? billName) => billName switch
    {
        DueBillNames.Electricity => nameof(Electricity),
        DueBillNames.CableNet => nameof(CableNet),
        DueBillNames.Services => nameof(Services),
        DueBillNames.Water => nameof(Water),
        DueBillNames.Grocery => nameof(Grocery),
        DueBillNames.Gas => nameof(Index),
        _ => nameof(Index)
    };

    private static MarkPaidViewModel ToPayBill(MaintenanceBill bill, DateOnly today) => new()
    {
        Id = bill.Id,
        ReferenceNo = bill.ReferenceNo,
        ResidentName = bill.Resident.ResidentName,
        ResidentNo = bill.ResidentNo ?? bill.Resident.ResidentNo ?? bill.Resident.CustomerId,
        BillName = bill.BillName,
        BillMonthLabel = bill.BillMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
        UnitNo = bill.Resident.UnitNo,
        Tower = bill.Resident.Tower,
        Amount = bill.Amount,
        Arrears = bill.Arrears,
        LateCharge = bill.LateCharge,
        TotalWithinDue = bill.TotalWithinDue,
        TotalAfterDue = bill.TotalAfterDue,
        DueDate = bill.DueDate,
        PayableNow = bill.PayableNow(today)
    };

    private static bool TryParseMonth(string? value, out DateOnly month) =>
        MaintenanceBillCalculator.TryParseMonth(value, out month);

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public async Task<IActionResult> Reports(string? month, DateOnly? from, DateOnly? to, string? tower, string? tab, CancellationToken cancellationToken)
    {
        var model = await _bills.BuildReportsAsync(month, from, to, tower, cancellationToken);
        model.ActiveTab = tab switch
        {
            "outstanding" => "outstanding",
            "comparison" => "comparison",
            _ => "collection"
        };
        return View(model);
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.BillingView)]
    public async Task<IActionResult> ExportCsv(string kind, string? month, DateOnly? from, DateOnly? to, string? tower, CancellationToken cancellationToken)
    {
        var model = await _bills.BuildReportsAsync(month, from, to, tower, cancellationToken);
        var inv = CultureInfo.InvariantCulture;
        var rows = new List<string[]>();
        string fileKind;
        if (string.Equals(kind, "outstanding", StringComparison.OrdinalIgnoreCase))
        {
            fileKind = "outstanding";
            rows.Add(["Unit", "Tower", "Resident", "Unpaid months", "Outstanding", "Oldest unpaid"]);
            foreach (var r in model.Outstanding)
                rows.Add([r.UnitNo ?? "", r.Tower ?? "", r.ResidentName, r.UnpaidMonths.ToString(inv), r.Outstanding.ToString("0.##", inv), r.OldestMonth.ToString("yyyy-MM", inv)]);
            rows.Add(["", "", "Total", "", model.OutstandingTotal.ToString("0.##", inv), ""]);
        }
        else if (string.Equals(kind, "comparison", StringComparison.OrdinalIgnoreCase))
        {
            fileKind = "comparison";
            rows.Add(["Month", "Billed", "Collected", "Outstanding", "Collection %"]);
            foreach (var r in model.Comparison)
                rows.Add([r.Month.ToString("yyyy-MM", inv), r.Billed.ToString("0.##", inv), r.Collected.ToString("0.##", inv), r.Outstanding.ToString("0.##", inv), r.CollectionRate.ToString("0.0", inv)]);
        }
        else
        {
            fileKind = "collection";
            rows.Add(["Paid date", "Resident", "Unit", "Tower", "Reference", "Bill month", "Amount"]);
            foreach (var r in model.Payments)
                rows.Add([r.PaidAt.ToString("yyyy-MM-dd", inv), r.ResidentName, r.UnitNo ?? "", r.Tower ?? "", r.ReferenceNo, r.BillMonth.ToString("yyyy-MM", inv), r.Amount.ToString("0.##", inv)]);
            rows.Add(["", "", "", "", "", "Total", model.PaymentsTotal.ToString("0.##", inv)]);
        }

        return File(ToCsv(rows), "text/csv", $"billing-{fileKind}-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
    }

    private static byte[] ToCsv(IEnumerable<string[]> rows)
    {
        static string Esc(string value)
        {
            if (value.IndexOfAny(['"', ',', '\n', '\r']) >= 0)
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            return value;
        }

        var sb = new StringBuilder();
        sb.Append('\uFEFF');
        foreach (var row in rows)
            sb.AppendLine(string.Join(",", row.Select(Esc)));
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

}
