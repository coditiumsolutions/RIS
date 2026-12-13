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
                b.ReferenceNo.ToLower().Contains(term) ||
                b.Resident.ResidentName.ToLower().Contains(term) ||
                b.Resident.CustomerId.ToLower().Contains(term) ||
                (b.Resident.UnitNo != null && b.Resident.UnitNo.ToLower().Contains(term)));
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
                b.Resident.CustomerId.ToLower().Contains(term) ||
                (b.Resident.ResidentNo != null && b.Resident.ResidentNo.ToLower().Contains(term)) ||
                (b.Resident.UnitNo != null && b.Resident.UnitNo.ToLower().Contains(term)));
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
        var page = await BuildCompositePrintPageAsync(billMonth, selectedResidentIds, cancellationToken);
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
        var page = await BuildCompositePrintPageAsync(billMonth, [residentId], cancellationToken);
        if (page.Bills.Count == 0)
            return NotFound();

        return View("CompositePrint", page);
    }

    private async Task<CompositeBillsPrintPageModel> BuildCompositePrintPageAsync(
        DateOnly billMonth,
        IReadOnlyList<int> residentIds,
        CancellationToken cancellationToken)
    {
        var ids = residentIds.Where(id => id > 0).Distinct().ToList();
        var today = _timeZone.Today;
        var billOrder = DueBillNames.All
            .Select((name, index) => (name, index))
            .ToDictionary(x => x.name, x => x.index, StringComparer.OrdinalIgnoreCase);

        var rows = await _db.MaintenanceBills.AsNoTracking()
            .Include(b => b.Resident)
            .Where(b => b.BillMonth == billMonth && ids.Contains(b.ResidentId))
            .ToListAsync(cancellationToken);

        var composites = rows
            .GroupBy(b => b.ResidentId)
            .Select(g =>
            {
                var first = g.First();
                var resident = first.Resident;
                var lines = g
                    .OrderBy(b => billOrder.TryGetValue(b.BillName, out var ord) ? ord : 99)
                    .ThenBy(b => b.BillName)
                    .Select(b => new CompositeBillLine
                    {
                        BillId = b.Id,
                        BillName = b.BillName,
                        ReferenceNo = b.ReferenceNo,
                        Amount = b.Amount,
                        Arrears = b.Arrears,
                        LateCharge = b.LateCharge,
                        TotalWithinDue = b.TotalWithinDue,
                        TotalAfterDue = b.TotalAfterDue,
                        Status = b.DisplayStatus(today),
                        DueDate = b.DueDate
                    })
                    .ToList();

                return new CompositeBillPrintModel
                {
                    ResidentId = resident.Uid,
                    ResidentName = resident.ResidentName,
                    CustomerId = resident.CustomerId,
                    ResidentNo = resident.ResidentNo,
                    UnitNo = resident.UnitNo,
                    Tower = resident.Tower,
                    Block = resident.Block,
                    Floor = resident.Floor,
                    Street = resident.Street,
                    BillMonth = billMonth,
                    IssueDate = g.Min(b => b.IssueDate),
                    DueDate = g.Max(b => b.DueDate),
                    Lines = lines
                };
            })
            .OrderBy(c => c.Tower)
            .ThenBy(c => c.UnitNo)
            .ThenBy(c => c.ResidentName)
            .ToList();

        return new CompositeBillsPrintPageModel
        {
            Bills = composites,
            MonthLabel = billMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            BackUrl = Url.Action(nameof(PrintBills), "Billing", new { area = "Staff", month = billMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture) }) ?? "/"
        };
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
        var model = ToMarkPaid(bill);
        model.PaidAmount = bill.PayableNow(today);
        model.PaidAt = today;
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

        if (!ModelState.IsValid)
        {
            var again = ToMarkPaid(bill);
            again.PaidAmount = model.PaidAmount;
            again.PaidAt = model.PaidAt;
            again.Remarks = model.Remarks;
            return View(again);
        }

        var received = decimal.Round(model.PaidAmount!.Value, 2);
        var paidAt = model.PaidAt!.Value;
        var remarks = string.IsNullOrWhiteSpace(model.Remarks) ? null : model.Remarks.Trim();

        // A bill that carries arrears: when the full amount (including arrears) is received, the earlier
        // unpaid bills of the same type are settled too. Each bill keeps only its own share of the payment.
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
                earlier.PaidRemarks = $"Settled with bill {bill.ReferenceNo}";
            }
            settledArrears = arrearsDue;
        }

        bill.Status = BillStatuses.Paid;
        bill.PaidAmount = received - settledArrears;
        bill.PaidAt = paidAt;
        bill.PaidRemarks = settledArrears > 0
            ? string.Join(" | ", new[] { remarks, $"Received {received:N0} incl. arrears {settledArrears:N0}" }.Where(x => x != null))
            : remarks;
        if (bill.PaidRemarks is { Length: > 300 })
            bill.PaidRemarks = bill.PaidRemarks[..300];
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Marked bill {bill.ReferenceNo} paid (received {received:0.##}{(settledArrears > 0 ? $", settled {earlierUnpaid.Count} earlier bill(s)" : "")}) for {bill.Resident.ResidentName}",
            cancellationToken);

        TempData["Success"] = settledArrears > 0
            ? $"Bill {bill.ReferenceNo} marked as paid. {earlierUnpaid.Count} earlier unpaid bill(s) were settled with it."
            : $"Bill {bill.ReferenceNo} marked as paid.";
        return RedirectToBillList(bill);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.BillingManage)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var bill = await _db.MaintenanceBills.Include(b => b.Resident)
            .SingleOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (bill is null)
            return NotFound();

        if (bill.IsPaid)
        {
            TempData["Error"] = "Paid bills cannot be deleted.";
            return RedirectToBillList(bill);
        }

        _db.MaintenanceBills.Remove(bill);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Deleted unpaid bill {bill.ReferenceNo} for {bill.Resident.ResidentName}",
            cancellationToken);

        TempData["Success"] = $"Bill {bill.ReferenceNo} deleted.";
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

    private static MarkPaidViewModel ToMarkPaid(MaintenanceBill bill) => new()
    {
        Id = bill.Id,
        ReferenceNo = bill.ReferenceNo,
        ResidentName = bill.Resident.ResidentName,
        BillMonthLabel = bill.BillMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
        TotalWithinDue = bill.TotalWithinDue,
        TotalAfterDue = bill.TotalAfterDue,
        DueDate = bill.DueDate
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
