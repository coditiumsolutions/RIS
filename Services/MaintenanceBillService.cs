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

public sealed record DueBillGenerationRequest(
    IReadOnlyList<int> ResidentIds,
    DateOnly BillMonth,
    DateOnly IssueDate,
    DateOnly DueDate,
    decimal LateChargePercent,
    string? CreatedBy);

public sealed record DueBillGenerationResult(
    int Created,
    int SkippedExisting,
    int SkippedNoDueBills,
    int ResidentsProcessed,
    decimal TotalBilled);

/// <summary>Pure bill arithmetic, kept separate so it is easy to unit test and to change per client.</summary>
public static class MaintenanceBillCalculator
{
    public const decimal DefaultLateChargePercent = 10m;

    public static DateOnly FirstOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

    /// <summary>Default due date: the 10th of the month following the bill month.</summary>
    public static DateOnly DefaultDueDate(DateOnly billMonth) =>
        new DateOnly(billMonth.Year, billMonth.Month, 1).AddMonths(1).AddDays(9);

    public static string ReferenceNo(string customerId, DateOnly billMonth, string? billName = null)
    {
        var cleaned = new string((customerId ?? string.Empty)
            .Where(c => char.IsLetterOrDigit(c) || c == '-')
            .ToArray());
        if (cleaned.Length > 40)
            cleaned = cleaned[..40];

        var type = new string((billName ?? DueBillNames.Maintenance)
            .Where(c => char.IsLetterOrDigit(c))
            .ToArray());
        if (string.IsNullOrWhiteSpace(type))
            type = "Bill";
        if (type.Length > 12)
            type = type[..12];

        return $"RIS-{cleaned}-{billMonth:yyyyMM}-{type}";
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
    private readonly BusinessTimeZone _timeZone;

    public MaintenanceBillService(ApplicationDbContext db, BusinessTimeZone timeZone)
    {
        _db = db;
        _timeZone = timeZone;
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
            .Select(r => new { r.Uid, r.CustomerId, r.ResidentNo })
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
                ResidentNo = string.IsNullOrWhiteSpace(resident.ResidentNo) ? resident.CustomerId : resident.ResidentNo,
                BillName = DueBillNames.Maintenance,
                ReferenceNo = MaintenanceBillCalculator.ReferenceNo(resident.CustomerId, month, DueBillNames.Maintenance),
                IssueDate = request.IssueDate,
                DueDate = request.DueDate,
                Status = BillStatuses.Unpaid,
                CreatedAt = now,
                CreatedBy = request.CreatedBy
            };
            bill.ApplyBillingPeriod(month);
            arrearsByResident.TryGetValue(resident.Uid, out var arrears);
            MaintenanceBillCalculator.ApplyAmounts(bill, request.Amount, arrears, request.LateChargePercent);
            _db.MaintenanceBills.Add(bill);
            created++;
            totalBilled += bill.TotalWithinDue;
        }

        if (created > 0)
            await _db.SaveChangesAsync(cancellationToken);

        var serviceCharges = await ApplyServiceChargesAsync(
            residents.Select(r => (r.Uid, r.CustomerId, r.ResidentNo)).ToList(),
            month,
            request.IssueDate,
            request.DueDate,
            request.LateChargePercent,
            request.CreatedBy,
            cancellationToken);
        created += serviceCharges.Created;
        totalBilled += serviceCharges.TotalBilled;

        return new BillGenerationResult(created, skipped, totalBilled);
    }

    /// <summary>
    /// For each selected resident, creates one payment bill per active due-bill template
    /// using Billing Setup (month, generation date, due date). Rows are stored in dbo.Bills.
    /// Also creates a Service Charges row from unbilled complaint charges for that month.
    /// </summary>
    public async Task<DueBillGenerationResult> GenerateFromDueBillsAsync(
        DueBillGenerationRequest request,
        CancellationToken cancellationToken)
    {
        var month = MaintenanceBillCalculator.FirstOfMonth(request.BillMonth);
        var residentIds = request.ResidentIds.Distinct().ToList();
        if (residentIds.Count == 0)
            return new DueBillGenerationResult(0, 0, 0, 0, 0m);

        var residents = await _db.Residents
            .Where(r => residentIds.Contains(r.Uid) && r.IsActive)
            .Select(r => new { r.Uid, r.CustomerId, r.ResidentNo, r.BillingStatus })
            .ToListAsync(cancellationToken);

        var dueBills = await _db.ResidentDueBills
            .Where(b => residentIds.Contains(b.ResidentId) && b.Status == DueBillStatuses.Active)
            .Select(b => new { b.Uid, b.ResidentId, b.BillName, b.BillTotal })
            .ToListAsync(cancellationToken);

        var dueByResident = dueBills.GroupBy(b => b.ResidentId).ToDictionary(g => g.Key, g => g.ToList());

        var existingKeys = (await _db.MaintenanceBills
                .Where(b => b.BillMonth == month && residentIds.Contains(b.ResidentId))
                .Select(b => new { b.ResidentId, b.BillName })
                .ToListAsync(cancellationToken))
            .Select(b => (b.ResidentId, b.BillName))
            .ToHashSet();

        var usedRefs = (await _db.MaintenanceBills
                .Select(b => b.ReferenceNo)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var arrearsRows = await _db.MaintenanceBills
            .Where(b => residentIds.Contains(b.ResidentId) && b.BillMonth < month && b.Status == BillStatuses.Unpaid)
            .GroupBy(b => new { b.ResidentId, b.BillName })
            .Select(g => new { g.Key.ResidentId, g.Key.BillName, Total = g.Sum(b => b.Amount) })
            .ToListAsync(cancellationToken);
        var arrearsLookup = arrearsRows.ToDictionary(x => (x.ResidentId, x.BillName), x => x.Total);

        var now = DateTime.UtcNow;
        var created = 0;
        var skippedExisting = 0;
        var skippedNoDueBills = 0;
        var totalBilled = 0m;
        var chargeEligible = new List<(int Uid, string CustomerId, string? ResidentNo)>();

        foreach (var resident in residents)
        {
            if (string.Equals(resident.BillingStatus, ResidentBillingStatuses.Exempt, StringComparison.OrdinalIgnoreCase))
            {
                skippedNoDueBills++;
                continue;
            }

            chargeEligible.Add((resident.Uid, resident.CustomerId, resident.ResidentNo));

            if (!dueByResident.TryGetValue(resident.Uid, out var templates) || templates.Count == 0)
            {
                skippedNoDueBills++;
            }
            else
            {
                foreach (var template in templates)
                {
                    if (existingKeys.Contains((resident.Uid, template.BillName)))
                    {
                        skippedExisting++;
                        continue;
                    }

                    var reference = MaintenanceBillCalculator.ReferenceNo(resident.CustomerId, month, template.BillName);
                    if (!usedRefs.Add(reference))
                        reference = $"{reference}-{template.Uid}";

                    var bill = new MaintenanceBill
                    {
                        ResidentId = resident.Uid,
                        ResidentNo = string.IsNullOrWhiteSpace(resident.ResidentNo) ? resident.CustomerId : resident.ResidentNo,
                        BillName = template.BillName,
                        DueBillId = template.Uid,
                        ReferenceNo = reference,
                        IssueDate = request.IssueDate,
                        DueDate = request.DueDate,
                        Status = BillStatuses.Unpaid,
                        CreatedAt = now,
                        CreatedBy = request.CreatedBy
                    };
                    bill.ApplyBillingPeriod(month);

                    arrearsLookup.TryGetValue((resident.Uid, template.BillName), out var arrears);
                    MaintenanceBillCalculator.ApplyAmounts(bill, template.BillTotal, arrears, request.LateChargePercent);
                    _db.MaintenanceBills.Add(bill);
                    existingKeys.Add((resident.Uid, template.BillName));
                    created++;
                    totalBilled += bill.TotalWithinDue;
                }
            }
        }

        if (created > 0)
            await _db.SaveChangesAsync(cancellationToken);

        var serviceCharges = await ApplyServiceChargesAsync(
            chargeEligible,
            month,
            request.IssueDate,
            request.DueDate,
            request.LateChargePercent,
            request.CreatedBy,
            cancellationToken);
        created += serviceCharges.Created;
        totalBilled += serviceCharges.TotalBilled;

        return new DueBillGenerationResult(created, skippedExisting, skippedNoDueBills, residents.Count, totalBilled);
    }

    /// <summary>
    /// Creates one Service Charges bill per resident for the billing month from unbilled
    /// complaint charges, then links those complaints to the new bill.
    /// </summary>
    private async Task<(int Created, decimal TotalBilled)> ApplyServiceChargesAsync(
        IReadOnlyList<(int Uid, string CustomerId, string? ResidentNo)> residents,
        DateOnly month,
        DateOnly issueDate,
        DateOnly dueDate,
        decimal lateChargePercent,
        string? createdBy,
        CancellationToken cancellationToken)
    {
        if (residents.Count == 0)
            return (0, 0m);

        var residentIds = residents.Select(r => r.Uid).ToList();
        var year = month.Year;
        var monthNumber = month.Month;

        var pending = await _db.Complaints
            .Where(c => residentIds.Contains(c.ResidentId)
                && c.ServiceChargesBillId == null
                && c.ChargeAmount != null
                && c.ChargeAmount > 0
                && c.ChargeBillingYear == year
                && c.ChargeBillingMonth == monthNumber)
            .Select(c => new { c.Uid, c.ResidentId, Amount = c.ChargeAmount!.Value })
            .ToListAsync(cancellationToken);

        if (pending.Count == 0)
            return (0, 0m);

        var sums = pending
            .GroupBy(c => c.ResidentId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

        var existingService = (await _db.MaintenanceBills
                .Where(b => b.BillMonth == month
                    && residentIds.Contains(b.ResidentId)
                    && b.BillName == DueBillNames.ServiceCharges)
                .Select(b => b.ResidentId)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var usedRefs = (await _db.MaintenanceBills
                .Select(b => b.ReferenceNo)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var arrearsRows = await _db.MaintenanceBills
            .Where(b => residentIds.Contains(b.ResidentId)
                && b.BillMonth < month
                && b.Status == BillStatuses.Unpaid
                && b.BillName == DueBillNames.ServiceCharges)
            .GroupBy(b => b.ResidentId)
            .Select(g => new { ResidentId = g.Key, Total = g.Sum(b => b.Amount) })
            .ToListAsync(cancellationToken);
        var arrearsLookup = arrearsRows.ToDictionary(x => x.ResidentId, x => x.Total);

        var now = DateTime.UtcNow;
        var created = 0;
        var totalBilled = 0m;
        var billByResident = new Dictionary<int, MaintenanceBill>();

        foreach (var resident in residents)
        {
            if (!sums.TryGetValue(resident.Uid, out var amount) || amount <= 0)
                continue;
            if (existingService.Contains(resident.Uid))
                continue;

            var reference = MaintenanceBillCalculator.ReferenceNo(resident.CustomerId, month, DueBillNames.ServiceCharges);
            if (!usedRefs.Add(reference))
                reference = $"{reference}-{resident.Uid}";

            var bill = new MaintenanceBill
            {
                ResidentId = resident.Uid,
                ResidentNo = string.IsNullOrWhiteSpace(resident.ResidentNo) ? resident.CustomerId : resident.ResidentNo,
                BillName = DueBillNames.ServiceCharges,
                ReferenceNo = reference,
                IssueDate = issueDate,
                DueDate = dueDate,
                Status = BillStatuses.Unpaid,
                CreatedAt = now,
                CreatedBy = createdBy
            };
            bill.ApplyBillingPeriod(month);
            arrearsLookup.TryGetValue(resident.Uid, out var arrears);
            MaintenanceBillCalculator.ApplyAmounts(bill, amount, arrears, lateChargePercent);
            _db.MaintenanceBills.Add(bill);
            billByResident[resident.Uid] = bill;
            created++;
            totalBilled += bill.TotalWithinDue;
        }

        if (created == 0)
            return (0, 0m);

        await _db.SaveChangesAsync(cancellationToken);

        var complaintIdsByResident = pending
            .GroupBy(c => c.ResidentId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Uid).ToList());

        foreach (var (residentId, bill) in billByResident)
        {
            if (!complaintIdsByResident.TryGetValue(residentId, out var complaintIds))
                continue;

            var complaints = await _db.Complaints
                .Where(c => complaintIds.Contains(c.Uid) && c.ServiceChargesBillId == null)
                .ToListAsync(cancellationToken);
            foreach (var complaint in complaints)
                complaint.ServiceChargesBillId = bill.Id;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (created, totalBilled);
    }

    public async Task<OperatorBillingProfile> GetOrCreateOperatorProfileAsync(CancellationToken cancellationToken)
    {
        var profile = await _db.OperatorBillingProfiles
            .SingleOrDefaultAsync(p => p.Id == OperatorBillingProfile.SingletonId, cancellationToken);

        if (profile is not null)
            return profile;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var month = MaintenanceBillCalculator.FirstOfMonth(today);
        profile = new OperatorBillingProfile
        {
            Id = OperatorBillingProfile.SingletonId,
            BillingMonth = month,
            IssueDate = month,
            DueDate = MaintenanceBillCalculator.DefaultDueDate(month),
            LateChargePercent = MaintenanceBillCalculator.DefaultLateChargePercent,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = "system"
        };
        _db.OperatorBillingProfiles.Add(profile);
        await _db.SaveChangesAsync(cancellationToken);
        return profile;
    }

    public async Task SaveOperatorProfileAsync(
        DateOnly billingMonth,
        DateOnly issueDate,
        DateOnly dueDate,
        decimal lateChargePercent,
        string? updatedBy,
        CancellationToken cancellationToken)
    {
        var profile = await GetOrCreateOperatorProfileAsync(cancellationToken);
        profile.BillingMonth = MaintenanceBillCalculator.FirstOfMonth(billingMonth);
        profile.IssueDate = issueDate;
        profile.DueDate = dueDate;
        profile.LateChargePercent = lateChargePercent;
        profile.UpdatedAt = DateTime.UtcNow;
        profile.UpdatedBy = updatedBy;
        await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Builds one composite sheet per resident for the given billing month.</summary>
    public async Task<CompositeBillsPrintPageModel> BuildCompositePrintPageAsync(
        DateOnly billMonth,
        IReadOnlyList<int> residentIds,
        string backUrl,
        CancellationToken cancellationToken)
    {
        var month = MaintenanceBillCalculator.FirstOfMonth(billMonth);
        var ids = residentIds.Where(id => id > 0).Distinct().ToList();
        var today = _timeZone.Today;
        var billOrder = DueBillNames.PrintOrder
            .Select((name, index) => (name, index))
            .ToDictionary(x => x.name, x => x.index, StringComparer.OrdinalIgnoreCase);

        var rows = await _db.MaintenanceBills.AsNoTracking()
            .Include(b => b.Resident)
            .Where(b => b.BillMonth == month && ids.Contains(b.ResidentId))
            .ToListAsync(cancellationToken);

        var composites = rows
            .GroupBy(b => b.ResidentId)
            .Select(g =>
            {
                var resident = g.First().Resident;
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
                    BillMonth = month,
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
            MonthLabel = month.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            BackUrl = backUrl
        };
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
            .Where(b => b.ResidentId == bill.ResidentId
                && b.BillName == bill.BillName
                && b.BillMonth >= from
                && b.BillMonth < bill.BillMonth)
            .ToListAsync(cancellationToken);

        var history = new List<BillHistoryRow>();
        for (var i = 1; i <= 6; i++)
        {
            var m = bill.BillMonth.AddMonths(-i);
            var row = previous.FirstOrDefault(b => b.BillMonth == m);
            history.Add(new BillHistoryRow(m, row?.Amount ?? 0m, row is { IsPaid: true } ? (row.PaidAmount ?? row.Amount) : 0m));
        }

        return new MaintenanceBillPrintModel
        {
            Bill = bill,
            ResidentName = bill.Resident.ResidentName,
            CustomerId = bill.Resident.CustomerId,
            ResidentNo = bill.Resident.ResidentNo,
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
