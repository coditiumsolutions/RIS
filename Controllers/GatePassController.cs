using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Models;
using ResidentPortal.Security;
using ResidentPortal.Services;

namespace ResidentPortal.Controllers;

[Authorize(Policy = AuthPolicies.ResidentOnly)]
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
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null)
            return RedirectToAction("Login", "Home");

        var today = _timeZone.Today;
        var rows = await _db.GatePassRequests.AsNoTracking()
            .Where(g => g.ResidentId == userId.Value)
            .OrderByDescending(g => g.CreatedAtUtc)
            .Take(50)
            .ToListAsync(cancellationToken);

        var items = rows.Select(g => new GatePassListItem
        {
            Uid = g.Uid,
            ResidentId = g.ResidentId,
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
            PendingCount = items.Count(i => i.Status == GatePassStatuses.Pending),
            ApprovedCount = items.Count(i => i.Status == GatePassStatuses.Approved)
        });
    }

    [HttpGet]
    public IActionResult Apply()
    {
        ViewData["Title"] = "Apply for Gate Pass";
        return View(new ApplyGatePassViewModel
        {
            ValidFromDate = _timeZone.Today,
            ValidToDate = _timeZone.Today,
            NumberOfPersons = 1
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(ApplyGatePassViewModel model, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null)
            return RedirectToAction("Login", "Home");

        if (model.ValidFromDate.HasValue && model.ValidToDate.HasValue
            && model.ValidToDate.Value < model.ValidFromDate.Value)
            ModelState.AddModelError(nameof(model.ValidToDate), "Valid to date cannot be before valid from.");

        if (!ModelState.IsValid)
            return View(model);

        var now = DateTime.UtcNow;
        var pass = new GatePassRequest
        {
            ResidentId = userId.Value,
            Purpose = model.Purpose.Trim(),
            VehicleRegistrationNo = string.IsNullOrWhiteSpace(model.VehicleRegistrationNo) ? null : model.VehicleRegistrationNo.Trim(),
            ValidFromDate = model.ValidFromDate!.Value,
            ValidToDate = model.ValidToDate!.Value,
            NumberOfPersons = model.NumberOfPersons!.Value,
            ResidentNotes = string.IsNullOrWhiteSpace(model.ResidentNotes) ? null : model.ResidentNotes.Trim(),
            Status = GatePassStatuses.Pending,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            CreatedBy = User.Identity?.Name
        };

        _db.GatePassRequests.Add(pass);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync("Resident", userId, $"Applied for gate pass #{pass.Uid}", cancellationToken);

        TempData["Success"] = "Gate pass request submitted. Staff will review and approve it.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null)
            return RedirectToAction("Login", "Home");

        var pass = await _db.GatePassRequests
            .SingleOrDefaultAsync(g => g.Uid == id && g.ResidentId == userId.Value, cancellationToken);
        if (pass is null)
            return NotFound();

        if (pass.Status != GatePassStatuses.Pending)
        {
            TempData["Error"] = "Only pending requests can be cancelled.";
            return RedirectToAction(nameof(Index));
        }

        pass.Status = GatePassStatuses.Cancelled;
        pass.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync("Resident", userId, $"Cancelled gate pass #{pass.Uid}", cancellationToken);

        TempData["Success"] = "Gate pass request cancelled.";
        return RedirectToAction(nameof(Index));
    }
}
