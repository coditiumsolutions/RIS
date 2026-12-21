using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Models;
using ResidentPortal.Security;

namespace ResidentPortal.Controllers;

[Authorize(Policy = AuthPolicies.ResidentOnly)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class RentController : Controller
{
    private readonly ApplicationDbContext _db;

    public RentController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var residentId = User.GetUserId();
        if (residentId is null)
            return Forbid();

        var tenant = await _db.PlazaTenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.ResidentId == residentId.Value && t.IsActive, cancellationToken);

        ViewData["Title"] = "My Rent";
        if (tenant is null)
            return View(new MyRentViewModel());

        var leases = await _db.PlazaLeases.AsNoTracking()
            .Where(l => l.TenantId == tenant.Id)
            .OrderByDescending(l => l.Status == LeaseStatuses.Active)
            .Select(l => new MyRentLeaseItem
            {
                UnitCode = l.Unit.UnitCode,
                PropertyZone = l.Unit.PropertyZone,
                MonthlyRent = l.MonthlyRent,
                StartDate = l.StartDate,
                EndDate = l.EndDate,
                SecurityDepositAmount = l.SecurityDepositAmount,
                Status = l.Status
            })
            .ToListAsync(cancellationToken);

        var charges = await _db.RentCharges.AsNoTracking()
            .Where(c => c.TenantId == tenant.Id)
            .OrderByDescending(c => c.ChargeMonth)
            .Select(c => new RentChargeListItem
            {
                Id = c.Id,
                ReferenceNo = c.ReferenceNo,
                ChargeMonth = c.ChargeMonth,
                UnitCode = c.Unit.UnitCode,
                TenantName = tenant.DisplayName,
                TenantId = tenant.Id,
                DueDate = c.DueDate,
                TotalDue = c.TotalDue,
                AmountPaid = c.AmountPaid,
                Balance = c.Balance,
                Status = c.Status
            })
            .ToListAsync(cancellationToken);

        var payments = await _db.RentPayments.AsNoTracking()
            .Where(p => p.TenantId == tenant.Id)
            .GroupBy(p => new { p.ReceiptNo, p.PaidAt, p.PaymentMethod })
            .Select(g => new MyRentPaymentItem
            {
                ReceiptNo = g.Key.ReceiptNo,
                PaidAt = g.Key.PaidAt,
                PaymentMethod = g.Key.PaymentMethod,
                Amount = g.Sum(p => p.Amount)
            })
            .OrderByDescending(p => p.PaidAt)
            .ToListAsync(cancellationToken);

        var leaseIds = await _db.PlazaLeases.Where(l => l.TenantId == tenant.Id).Select(l => l.Id).ToListAsync(cancellationToken);
        var depositHeld = await _db.SecurityDepositEntries
            .Where(e => leaseIds.Contains(e.LeaseId))
            .SumAsync(e => e.EntryType == DepositEntryTypes.Refunded ? -e.Amount : e.Amount, cancellationToken);

        return View(new MyRentViewModel
        {
            TenantName = tenant.DisplayName,
            Outstanding = charges.Sum(c => c.Balance),
            DepositHeld = depositHeld,
            Leases = leases,
            Charges = charges,
            Payments = payments
        });
    }

    [HttpGet]
    public async Task<IActionResult> Receipt(string receiptNo, CancellationToken cancellationToken)
    {
        var residentId = User.GetUserId();
        if (residentId is null)
            return Forbid();

        var tenantId = await _db.PlazaTenants
            .Where(t => t.ResidentId == residentId.Value)
            .Select(t => (int?)t.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (tenantId is null)
            return NotFound();

        var payments = await _db.RentPayments.AsNoTracking()
            .Include(p => p.Tenant)
            .Include(p => p.Charge)
            .ThenInclude(c => c.Unit)
            .Where(p => p.ReceiptNo == receiptNo && p.TenantId == tenantId.Value)
            .ToListAsync(cancellationToken);
        if (payments.Count == 0)
            return NotFound();

        ViewData["Title"] = "Rent Receipt";
        return View("~/Areas/Staff/Views/Rent/Receipt.cshtml", new RentReceiptViewModel
        {
            ReceiptNo = receiptNo,
            PaidAt = payments[0].PaidAt,
            TenantName = payments[0].Tenant.DisplayName,
            PaymentMethod = payments[0].PaymentMethod,
            Remarks = payments[0].Remarks,
            CollectedBy = payments[0].CollectedBy,
            TotalAmount = payments.Sum(p => p.Amount),
            Lines = payments.Select(p => new RentReceiptLine
            {
                ReferenceNo = p.Charge.ReferenceNo,
                UnitCode = p.Charge.Unit.UnitCode,
                ChargeMonth = p.Charge.ChargeMonth,
                Amount = p.Amount
            }).ToList()
        });
    }
}
