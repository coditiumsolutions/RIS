using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Models;

namespace ResidentPortal.Services;

public sealed class RentManagementService
{
    private readonly ApplicationDbContext _db;
    private readonly BusinessTimeZone _timeZone;

    public RentManagementService(ApplicationDbContext db, BusinessTimeZone timeZone)
    {
        _db = db;
        _timeZone = timeZone;
    }

    public static IReadOnlyList<RentAllocation> Allocate(IEnumerable<(int ChargeId, decimal Balance)> openCharges, decimal amount)
    {
        if (amount <= 0)
            return [];

        var remaining = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        var allocations = new List<RentAllocation>();
        foreach (var charge in openCharges)
        {
            if (remaining <= 0)
                break;
            if (charge.Balance <= 0)
                continue;

            var applied = Math.Min(charge.Balance, remaining);
            allocations.Add(new RentAllocation(charge.ChargeId, applied));
            remaining -= applied;
        }

        return allocations;
    }

    public static string ChargeStatus(decimal totalDue, decimal amountPaid)
    {
        if (amountPaid <= 0)
            return RentChargeStatuses.Unpaid;
        if (amountPaid + 0.009m >= totalDue)
            return RentChargeStatuses.Paid;
        return RentChargeStatuses.Partial;
    }

    public async Task<int> GenerateMonthAsync(DateOnly month, CancellationToken cancellationToken)
    {
        var monthStart = new DateOnly(month.Year, month.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var leases = await _db.PlazaLeases
            .Include(l => l.Unit)
            .Where(l => l.Status == LeaseStatuses.Active
                        && l.StartDate <= monthEnd
                        && (l.EndDate == null || l.EndDate >= monthStart))
            .ToListAsync(cancellationToken);

        var created = 0;
        foreach (var lease in leases)
        {
            var exists = await _db.RentCharges.AnyAsync(
                c => c.LeaseId == lease.Id && c.ChargeMonth == monthStart,
                cancellationToken);
            if (exists)
                continue;

            var dueDay = Math.Clamp(lease.DueDay, 1, 28);
            var dueDate = new DateOnly(monthStart.Year, monthStart.Month, Math.Min(dueDay, DateTime.DaysInMonth(monthStart.Year, monthStart.Month)));
            var total = lease.MonthlyRent;
            _db.RentCharges.Add(new RentCharge
            {
                LeaseId = lease.Id,
                UnitId = lease.UnitId,
                TenantId = lease.TenantId,
                ChargeMonth = monthStart,
                ReferenceNo = $"RENT-{monthStart:yyyyMM}-{lease.Unit.UnitCode}",
                RentAmount = lease.MonthlyRent,
                LateFee = 0,
                TotalDue = total,
                AmountPaid = 0,
                Balance = total,
                DueDate = dueDate,
                Status = RentChargeStatuses.Unpaid,
                CreatedAt = DateTime.UtcNow
            });
            created++;
        }

        if (created > 0)
            await _db.SaveChangesAsync(cancellationToken);

        return created;
    }

    public async Task<string> CollectAsync(
        int tenantId,
        decimal amount,
        DateOnly paidAt,
        string paymentMethod,
        string? remarks,
        string? collectedBy,
        CancellationToken cancellationToken)
    {
        var openCharges = await _db.RentCharges
            .Where(c => c.TenantId == tenantId && c.Balance > 0)
            .OrderBy(c => c.ChargeMonth)
            .ThenBy(c => c.Id)
            .ToListAsync(cancellationToken);

        var outstanding = openCharges.Sum(c => c.Balance);
        if (amount <= 0)
            throw new InvalidOperationException("Enter a payment amount greater than zero.");
        if (amount > outstanding)
            throw new InvalidOperationException("Payment cannot be more than the outstanding rent.");

        var allocations = Allocate(openCharges.Select(c => (c.Id, c.Balance)), amount);
        var receiptNo = $"RR-{_timeZone.Today:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        foreach (var allocation in allocations)
        {
            var charge = openCharges.First(c => c.Id == allocation.ChargeId);
            charge.AmountPaid += allocation.Amount;
            charge.Balance = Math.Max(0, charge.TotalDue - charge.AmountPaid);
            charge.Status = ChargeStatus(charge.TotalDue, charge.AmountPaid);
            _db.RentPayments.Add(new RentPayment
            {
                ChargeId = charge.Id,
                TenantId = tenantId,
                ReceiptNo = receiptNo,
                Amount = allocation.Amount,
                PaidAt = paidAt,
                PaymentMethod = paymentMethod,
                Remarks = remarks,
                CollectedBy = collectedBy,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return receiptNo;
    }

    public async Task RecordDepositAsync(
        int leaseId,
        string entryType,
        decimal amount,
        DateOnly entryDate,
        string? paymentMethod,
        string? remarks,
        string? recordedBy,
        CancellationToken cancellationToken)
    {
        var lease = await _db.PlazaLeases.FirstOrDefaultAsync(l => l.Id == leaseId, cancellationToken)
            ?? throw new InvalidOperationException("Lease was not found.");

        if (amount <= 0)
            throw new InvalidOperationException("Enter a deposit amount greater than zero.");

        var held = await HeldDepositAsync(leaseId, cancellationToken);
        if (entryType == DepositEntryTypes.Refunded && amount > held)
            throw new InvalidOperationException("Refund cannot be more than the deposit currently held.");
        if (entryType == DepositEntryTypes.Received && held + amount > lease.SecurityDepositAmount)
            throw new InvalidOperationException("Received deposit cannot exceed the lease security deposit.");

        _db.SecurityDepositEntries.Add(new SecurityDepositEntry
        {
            LeaseId = leaseId,
            EntryType = entryType,
            Amount = amount,
            EntryDate = entryDate,
            PaymentMethod = paymentMethod,
            Remarks = remarks,
            RecordedBy = recordedBy,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<decimal> HeldDepositAsync(int leaseId, CancellationToken cancellationToken)
    {
        var entries = await _db.SecurityDepositEntries
            .Where(e => e.LeaseId == leaseId)
            .Select(e => new { e.EntryType, e.Amount })
            .ToListAsync(cancellationToken);

        return entries.Sum(e => e.EntryType == DepositEntryTypes.Refunded ? -e.Amount : e.Amount);
    }

    public async Task EndLeaseAsync(int leaseId, DateOnly endDate, CancellationToken cancellationToken)
    {
        var lease = await _db.PlazaLeases.Include(l => l.Unit).FirstOrDefaultAsync(l => l.Id == leaseId, cancellationToken)
            ?? throw new InvalidOperationException("Lease was not found.");

        if (lease.Status != LeaseStatuses.Active)
            throw new InvalidOperationException("Only an active lease can be ended.");
        if (endDate < lease.StartDate)
            throw new InvalidOperationException("End date cannot be before the lease start date.");

        lease.Status = LeaseStatuses.Ended;
        lease.EndDate = endDate;
        lease.EndedAt = DateTime.UtcNow;

        var stillRented = await _db.PlazaLeases.AnyAsync(
            l => l.UnitId == lease.UnitId && l.Id != lease.Id && l.Status == LeaseStatuses.Active,
            cancellationToken);
        if (!stillRented && lease.Unit.Status == PlazaUnitStatuses.Rented)
            lease.Unit.Status = PlazaUnitStatuses.Vacant;

        await _db.SaveChangesAsync(cancellationToken);
    }
}
