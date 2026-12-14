using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Models;
using ResidentPortal.Security;
using ResidentPortal.Services;

namespace ResidentPortal.Areas.Staff.Controllers;

[Area("Staff")]
[Authorize(Policy = AuthPolicies.StaffOnly, AuthenticationSchemes = AuthSchemes.Staff)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class GatePassController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly AuditLogger _audit;
    private readonly BusinessTimeZone _timeZone;

    public GatePassController(ApplicationDbContext db, AuditLogger audit, BusinessTimeZone timeZone)
    {
        _db = db;
        _audit = audit;
        _timeZone = timeZone;
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.GatePassView)]
    public async Task<IActionResult> Index(string? status, string? q, CancellationToken cancellationToken)
    {
        var today = _timeZone.Today;
        var query = _db.GatePassRequests.AsNoTracking().Include(g => g.Resident).AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(g => g.Status == status);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(g =>
                g.Resident.ResidentName.ToLower().Contains(term) ||
                g.Resident.CustomerId.ToLower().Contains(term) ||
                (g.Resident.ResidentNo != null && g.Resident.ResidentNo.ToLower().Contains(term)) ||
                g.Purpose.ToLower().Contains(term) ||
                (g.PassCode != null && g.PassCode.ToLower().Contains(term)));
        }

        var rows = await query
            .OrderByDescending(g => g.CreatedAtUtc)
            .Take(200)
            .ToListAsync(cancellationToken);

        var items = rows.Select(g => new GatePassListItem
        {
            Uid = g.Uid,
            ResidentId = g.ResidentId,
            ResidentName = g.Resident.ResidentName,
            CustomerId = g.Resident.CustomerId,
            ResidentNo = g.Resident.ResidentNo,
            UnitNo = g.Resident.UnitNo,
            Purpose = g.Purpose,
            VehicleRegistrationNo = g.VehicleRegistrationNo,
            ValidFromDate = g.ValidFromDate,
            ValidToDate = g.ValidToDate,
            NumberOfPersons = g.NumberOfPersons,
            Status = GatePassStatuses.Effective(g.Status, g.ValidToDate, today),
            PassCode = g.PassCode,
            CreatedAtUtc = g.CreatedAtUtc
        }).ToList();

        ViewData["Title"] = "Gate Pass";
        return View(new GatePassListViewModel
        {
            Items = items,
            StatusFilter = status,
            SearchQuery = q,
            PendingCount = await _db.GatePassRequests.CountAsync(g => g.Status == GatePassStatuses.Pending, cancellationToken),
            ApprovedCount = await _db.GatePassRequests.CountAsync(g => g.Status == GatePassStatuses.Approved, cancellationToken)
        });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.GatePassManage)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new StaffCreateGatePassViewModel
        {
            ValidFromDate = _timeZone.Today,
            ValidToDate = _timeZone.Today,
            NumberOfPersons = 1
        };
        await PopulateResidentsAsync(model, cancellationToken);
        ViewData["Title"] = "Create Gate Pass";
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.GatePassManage)]
    public async Task<IActionResult> Create(StaffCreateGatePassViewModel model, CancellationToken cancellationToken)
    {
        await PopulateResidentsAsync(model, cancellationToken);
        if (!ValidateDates(model))
            return View(model);
        if (!ModelState.IsValid)
            return View(model);

        var residentId = model.ResidentId.GetValueOrDefault();
        var exists = await _db.Residents.AnyAsync(r => r.Uid == residentId && r.IsActive, cancellationToken);
        if (!exists)
        {
            ModelState.AddModelError(nameof(model.ResidentId), "Select an active resident.");
            return View(model);
        }

        var now = DateTime.UtcNow;
        var pass = new GatePassRequest
        {
            ResidentId = residentId,
            Purpose = model.Purpose.Trim(),
            VehicleRegistrationNo = string.IsNullOrWhiteSpace(model.VehicleRegistrationNo) ? null : model.VehicleRegistrationNo.Trim(),
            ValidFromDate = model.ValidFromDate!.Value,
            ValidToDate = model.ValidToDate!.Value,
            NumberOfPersons = model.NumberOfPersons!.Value,
            ResidentNotes = string.IsNullOrWhiteSpace(model.ResidentNotes) ? null : model.ResidentNotes.Trim(),
            StaffNotes = string.IsNullOrWhiteSpace(model.StaffNotes) ? null : model.StaffNotes.Trim(),
            Status = GatePassStatuses.Approved,
            PassCode = NewPassCode(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            ReviewedAtUtc = now,
            ReviewedBy = User.Identity?.Name,
            CreatedBy = User.Identity?.Name
        };

        _db.GatePassRequests.Add(pass);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", User.GetUserId(),
            $"Created approved gate pass #{pass.Uid} for resident {residentId}", cancellationToken);

        TempData["Success"] = $"Gate pass created and approved. Pass code: {pass.PassCode}";
        return RedirectToAction(nameof(Details), new { id = pass.Uid });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.GatePassView)]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var pass = await _db.GatePassRequests.AsNoTracking()
            .Include(g => g.Resident)
            .SingleOrDefaultAsync(g => g.Uid == id, cancellationToken);
        if (pass is null)
            return NotFound();

        ViewData["Title"] = $"Gate Pass #{pass.Uid}";
        return View(MapDetails(pass, User.HasPermission(StaffPermissions.GatePassManage)));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.GatePassManage)]
    public async Task<IActionResult> Approve(int id, CancellationToken cancellationToken)
    {
        var pass = await _db.GatePassRequests.Include(g => g.Resident)
            .SingleOrDefaultAsync(g => g.Uid == id, cancellationToken);
        if (pass is null)
            return NotFound();
        if (pass.Status != GatePassStatuses.Pending)
        {
            TempData["Error"] = "Only pending gate passes can be approved.";
            return RedirectToAction(nameof(Details), new { id });
        }

        pass.Status = GatePassStatuses.Approved;
        pass.PassCode ??= NewPassCode();
        pass.ReviewedAtUtc = DateTime.UtcNow;
        pass.ReviewedBy = User.Identity?.Name;
        pass.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", User.GetUserId(),
            $"Approved gate pass #{pass.Uid} for {pass.Resident.ResidentName}", cancellationToken);

        TempData["Success"] = $"Gate pass approved. Pass code: {pass.PassCode}";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.GatePassManage)]
    public async Task<IActionResult> Decline(DeclineGatePassViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Decline reason is required.";
            return RedirectToAction(nameof(Details), new { id = model.GatePassId });
        }

        var pass = await _db.GatePassRequests.Include(g => g.Resident)
            .SingleOrDefaultAsync(g => g.Uid == model.GatePassId, cancellationToken);
        if (pass is null)
            return NotFound();
        if (pass.Status != GatePassStatuses.Pending)
        {
            TempData["Error"] = "Only pending gate passes can be declined.";
            return RedirectToAction(nameof(Details), new { id = model.GatePassId });
        }

        pass.Status = GatePassStatuses.Declined;
        pass.DeclineReason = model.Reason.Trim();
        pass.ReviewedAtUtc = DateTime.UtcNow;
        pass.ReviewedBy = User.Identity?.Name;
        pass.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", User.GetUserId(),
            $"Declined gate pass #{pass.Uid} for {pass.Resident.ResidentName}", cancellationToken);

        TempData["Success"] = "Gate pass declined.";
        return RedirectToAction(nameof(Details), new { id = model.GatePassId });
    }

    private async Task PopulateResidentsAsync(StaffCreateGatePassViewModel model, CancellationToken cancellationToken)
    {
        model.Residents = await _db.Residents.AsNoTracking()
            .Where(r => r.IsActive)
            .OrderBy(r => r.ResidentName)
            .Select(r => new SelectListItem
            {
                Value = r.Uid.ToString(),
                Text = r.CustomerId + " — " + r.ResidentName
                    + (r.UnitNo != null && r.UnitNo != "" ? " (" + r.UnitNo + ")" : ""),
                Selected = model.ResidentId == r.Uid
            })
            .ToListAsync(cancellationToken);
    }

    private bool ValidateDates(ApplyGatePassViewModel model)
    {
        if (model.ValidFromDate.HasValue && model.ValidToDate.HasValue
            && model.ValidToDate.Value < model.ValidFromDate.Value)
        {
            ModelState.AddModelError(nameof(model.ValidToDate), "Valid to date cannot be before valid from.");
            return false;
        }

        return ModelState.IsValid;
    }

    private GatePassDetailsViewModel MapDetails(GatePassRequest pass, bool canManage)
    {
        var status = GatePassStatuses.Effective(pass.Status, pass.ValidToDate, _timeZone.Today);
        return new GatePassDetailsViewModel
        {
            Uid = pass.Uid,
            ResidentName = pass.Resident.ResidentName,
            CustomerId = pass.Resident.CustomerId,
            ResidentNo = pass.Resident.ResidentNo,
            UnitNo = pass.Resident.UnitNo,
            Tower = pass.Resident.Tower,
            Purpose = pass.Purpose,
            VehicleRegistrationNo = pass.VehicleRegistrationNo,
            ValidFromDate = pass.ValidFromDate,
            ValidToDate = pass.ValidToDate,
            NumberOfPersons = pass.NumberOfPersons,
            Status = status,
            PassCode = pass.PassCode,
            ResidentNotes = pass.ResidentNotes,
            StaffNotes = pass.StaffNotes,
            DeclineReason = pass.DeclineReason,
            CreatedAtUtc = pass.CreatedAtUtc,
            ReviewedAtUtc = pass.ReviewedAtUtc,
            ReviewedBy = pass.ReviewedBy,
            CanApprove = canManage && pass.Status == GatePassStatuses.Pending,
            CanDecline = canManage && pass.Status == GatePassStatuses.Pending,
            CanCancel = false
        };
    }

    private static string NewPassCode() =>
        "GP-" + DateTime.UtcNow.ToString("yyMMdd") + "-" + Random.Shared.Next(1000, 9999);
}
