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
}
