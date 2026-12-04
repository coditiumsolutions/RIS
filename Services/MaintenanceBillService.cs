using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Models;

namespace ResidentPortal.Services;

public sealed record BillGenerationRequest(
    DateOnly BillMonth,
    decimal Amount,
    DateOnly IssueDate,
    DateOnly DueDate,
    decimal LateChargePercent,
    string? CreatedBy);

public sealed record BillGenerationResult(int Created, int Skipped, decimal TotalBilled);

/// <summary>Pure bill arithmetic, kept separate so it is easy to unit test and to change per client.</summary>
public static class MaintenanceBillCalculator
{
    public const decimal DefaultLateChargePercent = 10m;

    public static DateOnly FirstOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

    /// <summary>Default due date: the 10th of the month following the bill month.</summary>
    public static DateOnly DefaultDueDate(DateOnly billMonth) =>
        new DateOnly(billMonth.Year, billMonth.Month, 1).AddMonths(1).AddDays(9);

    public static string ReferenceNo(string customerId, DateOnly billMonth)
    {
        var cleaned = new string((customerId ?? string.Empty)
            .Where(c => char.IsLetterOrDigit(c) || c == '-')
            .ToArray());
        if (cleaned.Length > 50)
            cleaned = cleaned[..50];
        return $"RIS-{cleaned}-{billMonth:yyyyMM}";
    }

    public static decimal LateCharge(decimal amount, decimal percent) =>
        Math.Round(amount * percent / 100m, 2, MidpointRounding.AwayFromZero);

    public static decimal CollectionRate(decimal billed, decimal collected) =>
        billed <= 0 ? 0m : Math.Round(collected * 100m / billed, 1, MidpointRounding.AwayFromZero);

    public static bool TryParseMonth(string? value, out DateOnly month)
    {
        month = default;
        if (string.IsNullOrWhiteSpace(value))
            return false;
        if (DateTime.TryParseExact(value.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
        {
            month = new DateOnly(dt.Year, dt.Month, 1);
            return true;
        }
        return false;
    }

    /// <summary>Fills Arrears, LateCharge and the two totals on <paramref name="bill"/>.</summary>
    public static void ApplyAmounts(MaintenanceBill bill, decimal amount, decimal arrears, decimal latePercent)
    {
        bill.Amount = amount;
        bill.Arrears = arrears;
        bill.LateCharge = LateCharge(amount, latePercent);
        bill.TotalWithinDue = amount + arrears;
        bill.TotalAfterDue = bill.TotalWithinDue + bill.LateCharge;
    }
}

public sealed class MaintenanceBillService
{
    private readonly ApplicationDbContext _db;

    public MaintenanceBillService(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Creates a bill for every active resident (vacant units included) that does not already have one
    /// for the month. Arrears are the principal of the resident's earlier unpaid bills.
    /// </summary>
    public async Task<BillGenerationResult> GenerateAsync(BillGenerationRequest request, CancellationToken cancellationToken)
    {
        var month = MaintenanceBillCalculator.FirstOfMonth(request.BillMonth);

        var residents = await _db.Residents
            .Where(r => r.IsActive)
            .Select(r => new { r.Uid, r.CustomerId })
            .ToListAsync(cancellationToken);

        var alreadyBilled = (await _db.MaintenanceBills
                .Where(b => b.BillMonth == month)
                .Select(b => b.ResidentId)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var arrearsByResident = (await _db.MaintenanceBills
                .Where(b => b.BillMonth < month && b.Status == BillStatuses.Unpaid)
                .GroupBy(b => b.ResidentId)
                .Select(g => new { ResidentId = g.Key, Total = g.Sum(b => b.Amount) })
                .ToListAsync(cancellationToken))
            .ToDictionary(x => x.ResidentId, x => x.Total);

        var now = DateTime.UtcNow;
        var created = 0;
        var skipped = 0;
        var totalBilled = 0m;

        foreach (var resident in residents)
        {
            if (alreadyBilled.Contains(resident.Uid))
            {
                skipped++;
                continue;
            }

            var bill = new MaintenanceBill
            {
                ResidentId = resident.Uid,
                BillMonth = month,
                ReferenceNo = MaintenanceBillCalculator.ReferenceNo(resident.CustomerId, month),
                IssueDate = request.IssueDate,
                DueDate = request.DueDate,
                Status = BillStatuses.Unpaid,
                CreatedAt = now,
                CreatedBy = request.CreatedBy
            };
            arrearsByResident.TryGetValue(resident.Uid, out var arrears);
            MaintenanceBillCalculator.ApplyAmounts(bill, request.Amount, arrears, request.LateChargePercent);
            _db.MaintenanceBills.Add(bill);
            created++;
            totalBilled += bill.TotalWithinDue;
        }

        if (created > 0)
            await _db.SaveChangesAsync(cancellationToken);

        return new BillGenerationResult(created, skipped, totalBilled);
    }

    /// <summary>Builds the printable bill model: resident details plus the six months before the bill month.</summary>
    public async Task<MaintenanceBillPrintModel?> BuildPrintModelAsync(int billId, int? onlyForResidentId, CancellationToken cancellationToken)
    {
        var bill = await _db.MaintenanceBills
            .AsNoTracking()
            .Include(b => b.Resident)
            .SingleOrDefaultAsync(b => b.Id == billId, cancellationToken);

        if (bill is null)
            return null;
        if (onlyForResidentId.HasValue && bill.ResidentId != onlyForResidentId.Value)
            return null;

        var from = bill.BillMonth.AddMonths(-6);
        var previous = await _db.MaintenanceBills
            .AsNoTracking()
            .Where(b => b.ResidentId == bill.ResidentId && b.BillMonth >= from && b.BillMonth < bill.BillMonth)
            .ToListAsync(cancellationToken);

        var history = new List<BillHistoryRow>();
        for (var i = 1; i <= 6; i++)
        {
            var m = bill.BillMonth.AddMonths(-i);
            var row = previous.SingleOrDefault(b => b.BillMonth == m);
            history.Add(new BillHistoryRow(m, row?.Amount ?? 0m, row is { IsPaid: true } ? (row.PaidAmount ?? row.Amount) : 0m));
        }

        return new MaintenanceBillPrintModel
        {
            Bill = bill,
            ResidentName = bill.Resident.ResidentName,
            CustomerId = bill.Resident.CustomerId,
            UnitNo = bill.Resident.UnitNo,
            Tower = bill.Resident.Tower,
            Block = bill.Resident.Block,
            Floor = bill.Resident.Floor,
            Street = bill.Resident.Street,
            History = history
        };
    }

    public async Task<BillingReportsViewModel> BuildReportsAsync(
        string? month,
        DateOnly? paidFrom,
        DateOnly? paidTo,
        string? tower,
        CancellationToken cancellationToken)
    {
        var months = await _db.MaintenanceBills.AsNoTracking()
            .Select(b => b.BillMonth).Distinct().OrderByDescending(m => m).ToListAsync(cancellationToken);
        var towers = await _db.Residents.AsNoTracking()
            .Where(r => r.Tower != null && r.Tower != "")
            .Select(r => r.Tower!).Distinct().OrderBy(t => t).ToListAsync(cancellationToken);

        var selectedMonth = MaintenanceBillCalculator.TryParseMonth(month, out var parsedMonth)
            ? parsedMonth
            : months.FirstOrDefault();
        if (selectedMonth == default)
            selectedMonth = MaintenanceBillCalculator.FirstOfMonth(DateOnly.FromDateTime(DateTime.UtcNow));

        var from = paidFrom ?? selectedMonth;
        var to = paidTo ?? selectedMonth.AddMonths(1).AddDays(-1);
        if (to < from)
            to = from;

        var payments = await _db.MaintenanceBills.AsNoTracking()
            .Where(b => b.Status == BillStatuses.Paid && b.PaidAt != null && b.PaidAt >= from && b.PaidAt <= to)
            .OrderByDescending(b => b.PaidAt)
            .ThenBy(b => b.Resident.ResidentName)
            .Select(b => new CollectionRow
            {
                PaidAt = b.PaidAt!.Value,
                ResidentName = b.Resident.ResidentName,
                UnitNo = b.Resident.UnitNo,
                Tower = b.Resident.Tower,
                ReferenceNo = b.ReferenceNo,
                BillMonth = b.BillMonth,
                Amount = b.PaidAmount ?? b.Amount
            })
            .ToListAsync(cancellationToken);

        var selectedMonthBills = await _db.MaintenanceBills.AsNoTracking()
            .Where(b => b.BillMonth == selectedMonth)
            .Select(b => new { b.Amount, b.Status, b.PaidAmount })
            .ToListAsync(cancellationToken);
        var monthBilled = selectedMonthBills.Sum(b => b.Amount);
        var monthCollected = selectedMonthBills.Where(b => b.Status == BillStatuses.Paid).Sum(b => b.PaidAmount ?? b.Amount);

        var unpaidQuery = _db.MaintenanceBills.AsNoTracking().Where(b => b.Status == BillStatuses.Unpaid);
        if (!string.IsNullOrWhiteSpace(tower))
            unpaidQuery = unpaidQuery.Where(b => b.Resident.Tower == tower);

        var outstanding = await unpaidQuery
            .GroupBy(b => new { b.ResidentId, b.Resident.ResidentName, b.Resident.UnitNo, b.Resident.Tower })
            .Select(g => new OutstandingRow
            {
                ResidentName = g.Key.ResidentName,
                UnitNo = g.Key.UnitNo,
                Tower = g.Key.Tower,
                UnpaidMonths = g.Count(),
                Outstanding = g.Sum(b => b.Amount),
                OldestMonth = g.Min(b => b.BillMonth)
            })
            .OrderByDescending(r => r.Outstanding)
            .ThenBy(r => r.ResidentName)
            .ToListAsync(cancellationToken);

        var latest = months.FirstOrDefault();
        var comparison = new List<MonthComparisonRow>();
        if (latest != default)
        {
            var start = latest.AddMonths(-11);
            var comparisonBills = await _db.MaintenanceBills.AsNoTracking()
                .Where(b => b.BillMonth >= start && b.BillMonth <= latest)
                .Select(b => new { b.BillMonth, b.Amount, b.Status, b.PaidAmount })
                .ToListAsync(cancellationToken);
            comparison = comparisonBills
                .GroupBy(b => b.BillMonth)
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    var billed = g.Sum(b => b.Amount);
                    var collected = g.Where(b => b.Status == BillStatuses.Paid).Sum(b => b.PaidAmount ?? b.Amount);
                    return new MonthComparisonRow
                    {
                        Month = g.Key,
                        Billed = billed,
                        Collected = collected,
                        Outstanding = g.Where(b => b.Status == BillStatuses.Unpaid).Sum(b => b.Amount),
                        CollectionRate = MaintenanceBillCalculator.CollectionRate(billed, collected)
                    };
                })
                .ToList();
        }

        return new BillingReportsViewModel
        {
            Months = months,
            Towers = towers,
            Month = selectedMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            PaidFrom = from,
            PaidTo = to,
            TowerFilter = tower,
            Payments = payments,
            PaymentsTotal = payments.Sum(p => p.Amount),
            MonthBilled = monthBilled,
            MonthCollected = monthCollected,
            MonthCollectionRate = MaintenanceBillCalculator.CollectionRate(monthBilled, monthCollected),
            Outstanding = outstanding,
            OutstandingTotal = outstanding.Sum(r => r.Outstanding),
            Comparison = comparison
        };
    }
}
