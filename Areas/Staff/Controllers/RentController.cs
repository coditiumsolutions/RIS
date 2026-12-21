using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Models;
using ResidentPortal.Security;
using ResidentPortal.Services;

namespace ResidentPortal.Areas.Staff.Controllers;

[Area("Staff")]
[Authorize(Policy = AuthPolicies.StaffOnly, AuthenticationSchemes = AuthSchemes.Staff)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class RentController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly RentManagementService _rent;
    private readonly PasswordService _passwords;
    private readonly AuditLogger _audit;
    private readonly BusinessTimeZone _timeZone;

    public RentController(
        ApplicationDbContext db,
        RentManagementService rent,
        PasswordService passwords,
        AuditLogger audit,
        BusinessTimeZone timeZone)
    {
        _db = db;
        _rent = rent;
        _passwords = passwords;
        _audit = audit;
        _timeZone = timeZone;
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.RentView)]
    public async Task<IActionResult> Index(string? month, string? status, string? q, CancellationToken cancellationToken)
    {
        var query = _db.RentCharges.AsNoTracking().AsQueryable();
        if (TryParseMonth(month, out var monthStart))
            query = query.Where(c => c.ChargeMonth == monthStart);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.Status == status);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c =>
                c.Tenant.DisplayName.Contains(term) ||
                c.Unit.UnitCode.Contains(term) ||
                c.ReferenceNo.Contains(term));
        }

        var charges = await query
            .OrderByDescending(c => c.ChargeMonth)
            .ThenBy(c => c.Unit.UnitCode)
            .Take(400)
            .Select(c => new RentChargeListItem
            {
                Id = c.Id,
                ReferenceNo = c.ReferenceNo,
                ChargeMonth = c.ChargeMonth,
                UnitCode = c.Unit.UnitCode,
                TenantName = c.Tenant.DisplayName,
                TenantId = c.TenantId,
                DueDate = c.DueDate,
                TotalDue = c.TotalDue,
                AmountPaid = c.AmountPaid,
                Balance = c.Balance,
                Status = c.Status
            })
            .ToListAsync(cancellationToken);

        ViewData["Title"] = "Rent Management";
        return View(new RentDashboardViewModel
        {
            Month = month,
            StatusFilter = status,
            SearchQuery = q,
            Charges = charges,
            TotalBilled = charges.Sum(c => c.TotalDue),
            TotalCollected = charges.Sum(c => c.AmountPaid),
            TotalOutstanding = charges.Sum(c => c.Balance),
            RentedUnitCount = await _db.PlazaUnits.CountAsync(u => u.IsActive && u.Status == PlazaUnitStatuses.Rented, cancellationToken),
            CanManage = User.HasPermission(StaffPermissions.RentManage),
            CanCollect = User.HasPermission(StaffPermissions.RentCollect)
        });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.RentManage)]
    public IActionResult Generate()
    {
        var today = _timeZone.Today;
        ViewData["Title"] = "Generate Rent";
        ViewData["Month"] = new DateOnly(today.Year, today.Month, 1).ToString("yyyy-MM", CultureInfo.InvariantCulture);
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.RentManage)]
    public async Task<IActionResult> Generate(string month, CancellationToken cancellationToken)
    {
        if (!TryParseMonth(month, out var monthStart))
        {
            TempData["Error"] = "Choose a valid rent month.";
            return RedirectToAction(nameof(Generate));
        }

        var created = await _rent.GenerateMonthAsync(monthStart, cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", User.GetUserId(), $"Generated {created} rent charges for {monthStart:yyyy-MM}", cancellationToken);
        TempData["Success"] = created == 0
            ? "No new rent charges were created. Active leases for that month may already be billed."
            : $"Generated {created} rent charge(s) for {monthStart:MMMM yyyy}.";
        return RedirectToAction(nameof(Index), new { month });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.RentView)]
    public async Task<IActionResult> Tenants(CancellationToken cancellationToken)
    {
        var tenants = await _db.PlazaTenants.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.DisplayName)
            .Select(t => new TenantListItem
            {
                Id = t.Id,
                TenantCode = t.TenantCode,
                Kind = t.Kind,
                DisplayName = t.DisplayName,
                Mobile = t.Mobile,
                ActiveLeaseCount = t.Leases.Count(l => l.Status == LeaseStatuses.Active),
                Outstanding = _db.RentCharges.Where(c => c.TenantId == t.Id).Sum(c => (decimal?)c.Balance) ?? 0,
                HasPortalLogin = t.ResidentId != null
            })
            .ToListAsync(cancellationToken);

        ViewData["Title"] = "Tenants";
        ViewData["CanManage"] = User.HasPermission(StaffPermissions.RentManage);
        ViewData["CanCollect"] = User.HasPermission(StaffPermissions.RentCollect);
        return View(tenants);
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.RentManage)]
    public async Task<IActionResult> CreateTenant(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Add Tenant";
        return View("EditTenant", await NewTenantModelAsync(cancellationToken));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.RentManage)]
    public async Task<IActionResult> CreateTenant(TenantEditViewModel model, CancellationToken cancellationToken)
    {
        await ValidateTenantAsync(model, null, cancellationToken);
        if (!ModelState.IsValid)
        {
            model.ResidentOptions = await ResidentOptionsAsync(cancellationToken);
            ViewData["Title"] = "Add Tenant";
            return View("EditTenant", model);
        }

        var tenant = new PlazaTenant { CreatedAt = DateTime.UtcNow, IsActive = true };
        ApplyTenant(tenant, model);
        tenant.ResidentId = await ResolveResidentIdAsync(model, cancellationToken);
        _db.PlazaTenants.Add(tenant);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", User.GetUserId(), $"Created tenant {tenant.DisplayName}", cancellationToken);
        TempData["Success"] = $"Tenant {tenant.DisplayName} added.";
        return RedirectToAction(nameof(Tenants));
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.RentManage)]
    public async Task<IActionResult> EditTenant(int id, CancellationToken cancellationToken)
    {
        var tenant = await _db.PlazaTenants.FirstOrDefaultAsync(t => t.Id == id && t.IsActive, cancellationToken);
        if (tenant is null)
            return NotFound();

        ViewData["Title"] = "Edit Tenant";
        return View(new TenantEditViewModel
        {
            Id = tenant.Id,
            TenantCode = tenant.TenantCode,
            Kind = tenant.Kind,
            DisplayName = tenant.DisplayName,
            BusinessName = tenant.BusinessName,
            ContactName = tenant.ContactName,
            IdentityNo = tenant.IdentityNo,
            Email = tenant.Email,
            Mobile = tenant.Mobile,
            Notes = tenant.Notes,
            ResidentId = tenant.ResidentId,
            ResidentOptions = await ResidentOptionsAsync(cancellationToken)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.RentManage)]
    public async Task<IActionResult> EditTenant(int id, TenantEditViewModel model, CancellationToken cancellationToken)
    {
        var tenant = await _db.PlazaTenants.FirstOrDefaultAsync(t => t.Id == id && t.IsActive, cancellationToken);
        if (tenant is null)
            return NotFound();

        model.Id = id;
        await ValidateTenantAsync(model, id, cancellationToken);
        if (!ModelState.IsValid)
        {
            model.ResidentOptions = await ResidentOptionsAsync(cancellationToken);
            ViewData["Title"] = "Edit Tenant";
            return View(model);
        }

        ApplyTenant(tenant, model);
        tenant.ResidentId = await ResolveResidentIdAsync(model, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = $"Tenant {tenant.DisplayName} updated.";
        return RedirectToAction(nameof(Tenants));
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.RentView)]
    public async Task<IActionResult> Leases(CancellationToken cancellationToken)
    {
        var leases = await _db.PlazaLeases.AsNoTracking()
            .Include(l => l.Unit)
            .Include(l => l.Tenant)
            .OrderByDescending(l => l.Status == LeaseStatuses.Active)
            .ThenBy(l => l.Unit.UnitCode)
            .ToListAsync(cancellationToken);

        ViewData["Title"] = "Leases";
        ViewData["CanManage"] = User.HasPermission(StaffPermissions.RentManage);
        return View(leases);
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.RentManage)]
    public async Task<IActionResult> CreateLease(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "New Lease";
        return View("EditLease", await NewLeaseModelAsync(cancellationToken));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.RentManage)]
    public async Task<IActionResult> CreateLease(LeaseEditViewModel model, CancellationToken cancellationToken)
    {
        await ValidateLeaseAsync(model, cancellationToken);
        if (!ModelState.IsValid)
        {
            await FillLeaseOptionsAsync(model, cancellationToken);
            ViewData["Title"] = "New Lease";
            return View("EditLease", model);
        }

        var unit = await _db.PlazaUnits.FirstAsync(u => u.Id == model.UnitId, cancellationToken);
        var lease = new PlazaLease
        {
            UnitId = model.UnitId,
            TenantId = model.TenantId,
            StartDate = model.StartDate,
            EndDate = model.EndDate,
            MonthlyRent = model.MonthlyRent,
            DueDay = model.DueDay,
            SecurityDepositAmount = model.SecurityDepositAmount,
            Status = LeaseStatuses.Active,
            Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        unit.Status = PlazaUnitStatuses.Rented;
        _db.PlazaLeases.Add(lease);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", User.GetUserId(), $"Created lease for unit {unit.UnitCode}", cancellationToken);
        TempData["Success"] = $"Lease created for {unit.UnitCode}. Record the security deposit next.";
        return RedirectToAction(nameof(Deposit), new { id = lease.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.RentManage)]
    public async Task<IActionResult> EndLease(int id, CancellationToken cancellationToken)
    {
        try
        {
            await _rent.EndLeaseAsync(id, _timeZone.Today, cancellationToken);
            TempData["Success"] = "Lease ended.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Leases));
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.RentCollect)]
    public async Task<IActionResult> Collect(int id, CancellationToken cancellationToken)
    {
        var tenant = await _db.PlazaTenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id && t.IsActive, cancellationToken);
        if (tenant is null)
            return NotFound();

        var open = await OpenChargesAsync(id, cancellationToken);
        ViewData["Title"] = "Collect Rent";
        return View(new RentCollectViewModel
        {
            TenantId = tenant.Id,
            TenantName = tenant.DisplayName,
            Outstanding = open.Sum(c => c.Balance),
            OpenCharges = open,
            PaidAt = _timeZone.Today,
            Amount = open.Sum(c => c.Balance)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.RentCollect)]
    public async Task<IActionResult> Collect(int id, RentCollectViewModel model, CancellationToken cancellationToken)
    {
        var tenant = await _db.PlazaTenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id && t.IsActive, cancellationToken);
        if (tenant is null)
            return NotFound();

        if (!PaymentMethods.All.Contains(model.PaymentMethod))
            ModelState.AddModelError(nameof(model.PaymentMethod), "Choose a payment method.");

        if (!ModelState.IsValid)
        {
            model.TenantId = id;
            model.TenantName = tenant.DisplayName;
            model.OpenCharges = await OpenChargesAsync(id, cancellationToken);
            model.Outstanding = model.OpenCharges.Sum(c => c.Balance);
            ViewData["Title"] = "Collect Rent";
            return View(model);
        }

        try
        {
            var receiptNo = await _rent.CollectAsync(id, model.Amount, model.PaidAt, model.PaymentMethod, model.Remarks, User.Identity?.Name, cancellationToken);
            await _audit.WriteAsync(User.GetStaffUserType() ?? "Staff", User.GetUserId(), $"Collected rent {receiptNo} from {tenant.DisplayName}", cancellationToken);
            return RedirectToAction(nameof(Receipt), new { receiptNo });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.Amount), ex.Message);
            model.TenantId = id;
            model.TenantName = tenant.DisplayName;
            model.OpenCharges = await OpenChargesAsync(id, cancellationToken);
            model.Outstanding = model.OpenCharges.Sum(c => c.Balance);
            ViewData["Title"] = "Collect Rent";
            return View(model);
        }
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.RentManage)]
    public async Task<IActionResult> Deposit(int id, CancellationToken cancellationToken)
    {
        var lease = await _db.PlazaLeases.AsNoTracking()
            .Include(l => l.Unit)
            .Include(l => l.Tenant)
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (lease is null)
            return NotFound();

        ViewData["Title"] = "Security Deposit";
        return View(new DepositCollectViewModel
        {
            LeaseId = lease.Id,
            UnitCode = lease.Unit.UnitCode,
            TenantName = lease.Tenant.DisplayName,
            RequiredAmount = lease.SecurityDepositAmount,
            HeldAmount = await _rent.HeldDepositAsync(lease.Id, cancellationToken),
            EntryDate = _timeZone.Today
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.RentManage)]
    public async Task<IActionResult> Deposit(int id, DepositCollectViewModel model, CancellationToken cancellationToken)
    {
        try
        {
            await _rent.RecordDepositAsync(id, model.EntryType, model.Amount, model.EntryDate, model.PaymentMethod, model.Remarks, User.Identity?.Name, cancellationToken);
            TempData["Success"] = "Security deposit updated.";
            return RedirectToAction(nameof(Leases));
        }
        catch (InvalidOperationException ex)
        {
            var lease = await _db.PlazaLeases.AsNoTracking().Include(l => l.Unit).Include(l => l.Tenant).FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
            if (lease is null)
                return NotFound();
            model.LeaseId = id;
            model.UnitCode = lease.Unit.UnitCode;
            model.TenantName = lease.Tenant.DisplayName;
            model.RequiredAmount = lease.SecurityDepositAmount;
            model.HeldAmount = await _rent.HeldDepositAsync(id, cancellationToken);
            ModelState.AddModelError(nameof(model.Amount), ex.Message);
            ViewData["Title"] = "Security Deposit";
            return View(model);
        }
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.RentView)]
    public async Task<IActionResult> Receipt(string receiptNo, CancellationToken cancellationToken)
    {
        var payments = await _db.RentPayments.AsNoTracking()
            .Include(p => p.Tenant)
            .Include(p => p.Charge)
            .ThenInclude(c => c.Unit)
            .Where(p => p.ReceiptNo == receiptNo)
            .OrderBy(p => p.Id)
            .ToListAsync(cancellationToken);
        if (payments.Count == 0)
            return NotFound();

        ViewData["Title"] = "Rent Receipt";
        return View(new RentReceiptViewModel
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

    private async Task<List<RentChargeListItem>> OpenChargesAsync(int tenantId, CancellationToken cancellationToken) =>
        await _db.RentCharges.AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.Balance > 0)
            .OrderBy(c => c.ChargeMonth)
            .Select(c => new RentChargeListItem
            {
                Id = c.Id,
                ReferenceNo = c.ReferenceNo,
                ChargeMonth = c.ChargeMonth,
                UnitCode = c.Unit.UnitCode,
                TenantName = c.Tenant.DisplayName,
                TenantId = c.TenantId,
                DueDate = c.DueDate,
                TotalDue = c.TotalDue,
                AmountPaid = c.AmountPaid,
                Balance = c.Balance,
                Status = c.Status
            })
            .ToListAsync(cancellationToken);

    private async Task ValidateTenantAsync(TenantEditViewModel model, int? id, CancellationToken cancellationToken)
    {
        if (!PlazaTenantKinds.All.Contains(model.Kind))
            ModelState.AddModelError(nameof(model.Kind), "Choose Person or Business.");

        var code = model.TenantCode.Trim();
        if (await _db.PlazaTenants.AnyAsync(t => t.TenantCode == code && t.Id != id, cancellationToken))
            ModelState.AddModelError(nameof(model.TenantCode), "This tenant code is already in use.");

        if (model.CreatePortalLogin)
        {
            if (string.IsNullOrWhiteSpace(model.Username))
                ModelState.AddModelError(nameof(model.Username), "Username is required to create a portal login.");
            if (string.IsNullOrWhiteSpace(model.Password) || model.Password.Length < 4)
                ModelState.AddModelError(nameof(model.Password), "Enter a password of at least 4 characters.");
            if (!string.IsNullOrWhiteSpace(model.Username) &&
                await _db.Residents.AnyAsync(r => r.Username == model.Username.Trim(), cancellationToken))
                ModelState.AddModelError(nameof(model.Username), "That portal username is already in use.");
        }
    }

    private async Task<int?> ResolveResidentIdAsync(TenantEditViewModel model, CancellationToken cancellationToken)
    {
        if (model.CreatePortalLogin)
        {
            var resident = new Resident
            {
                ResidentName = model.DisplayName.Trim(),
                Username = model.Username!.Trim(),
                CustomerId = $"T-{model.TenantCode.Trim()}",
                ResidentNo = model.TenantCode.Trim(),
                PasswordHash = _passwords.Hash(model.Password!),
                Email = model.Email,
                Mobile = model.Mobile,
                ResidencyType = ResidentResidencyTypes.Tenant,
                Occupancy = ResidentOccupancies.Residing,
                Status = "Active",
                IsActive = true,
                MustChangePassword = true,
                SecurityStamp = SecurityStampService.GenerateStamp(),
                BillingStatus = ResidentBillingStatuses.Active,
                CreatedAt = DateTime.UtcNow
            };
            _db.Residents.Add(resident);
            await _db.SaveChangesAsync(cancellationToken);
            return resident.Uid;
        }

        return model.ResidentId;
    }

    private async Task ValidateLeaseAsync(LeaseEditViewModel model, CancellationToken cancellationToken)
    {
        var unit = await _db.PlazaUnits.FirstOrDefaultAsync(u => u.Id == model.UnitId && u.IsActive, cancellationToken);
        if (unit is null)
            ModelState.AddModelError(nameof(model.UnitId), "Choose a unit.");
        else if (await _db.PlazaLeases.AnyAsync(l => l.UnitId == model.UnitId && l.Status == LeaseStatuses.Active, cancellationToken))
            ModelState.AddModelError(nameof(model.UnitId), "This unit already has an active lease.");

        if (!await _db.PlazaTenants.AnyAsync(t => t.Id == model.TenantId && t.IsActive, cancellationToken))
            ModelState.AddModelError(nameof(model.TenantId), "Choose a tenant.");
        if (model.EndDate is DateOnly end && end < model.StartDate)
            ModelState.AddModelError(nameof(model.EndDate), "End date cannot be before the start date.");
    }

    private async Task<TenantEditViewModel> NewTenantModelAsync(CancellationToken cancellationToken) => new()
    {
        ResidentOptions = await ResidentOptionsAsync(cancellationToken)
    };

    private async Task<LeaseEditViewModel> NewLeaseModelAsync(CancellationToken cancellationToken)
    {
        var model = new LeaseEditViewModel { StartDate = _timeZone.Today };
        await FillLeaseOptionsAsync(model, cancellationToken);
        return model;
    }

    private async Task FillLeaseOptionsAsync(LeaseEditViewModel model, CancellationToken cancellationToken)
    {
        var rentedIds = await _db.PlazaLeases.Where(l => l.Status == LeaseStatuses.Active).Select(l => l.UnitId).ToListAsync(cancellationToken);
        model.UnitOptions = await _db.PlazaUnits.AsNoTracking()
            .Where(u => u.IsActive && !rentedIds.Contains(u.Id) && u.Status != PlazaUnitStatuses.UnderConstruction)
            .OrderBy(u => u.UnitCode)
            .ToListAsync(cancellationToken);
        model.TenantOptions = await _db.PlazaTenants.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.DisplayName)
            .ToListAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<ResidentLookupItem>> ResidentOptionsAsync(CancellationToken cancellationToken) =>
        await _db.Residents.AsNoTracking()
            .Where(r => r.IsActive)
            .OrderBy(r => r.ResidentName)
            .Select(r => new ResidentLookupItem
            {
                Id = r.Uid,
                Name = r.ResidentName,
                CustomerId = r.CustomerId,
                ResidentNo = r.ResidentNo
            })
            .Take(500)
            .ToListAsync(cancellationToken);

    private static void ApplyTenant(PlazaTenant tenant, TenantEditViewModel model)
    {
        tenant.TenantCode = model.TenantCode.Trim();
        tenant.Kind = model.Kind;
        tenant.DisplayName = model.DisplayName.Trim();
        tenant.BusinessName = string.IsNullOrWhiteSpace(model.BusinessName) ? null : model.BusinessName.Trim();
        tenant.ContactName = string.IsNullOrWhiteSpace(model.ContactName) ? null : model.ContactName.Trim();
        tenant.IdentityNo = string.IsNullOrWhiteSpace(model.IdentityNo) ? null : model.IdentityNo.Trim();
        tenant.Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();
        tenant.Mobile = string.IsNullOrWhiteSpace(model.Mobile) ? null : model.Mobile.Trim();
        tenant.Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim();
    }

    private static bool TryParseMonth(string? month, out DateOnly monthStart)
    {
        monthStart = default;
        if (string.IsNullOrWhiteSpace(month))
            return false;
        if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return false;
        monthStart = parsed;
        return true;
    }
}
