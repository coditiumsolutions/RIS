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
public class UnitsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly AppSettingsService _settings;
    private readonly AuditLogger _audit;

    public UnitsController(ApplicationDbContext db, AppSettingsService settings, AuditLogger audit)
    {
        _db = db;
        _settings = settings;
        _audit = audit;
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.UnitsView)]
    public async Task<IActionResult> Index(string? status, string? zone, string? q, CancellationToken cancellationToken)
    {
        var query = _db.PlazaUnits.AsNoTracking().Where(u => u.IsActive);
        if (!string.IsNullOrWhiteSpace(status) && PlazaUnitStatuses.All.Contains(status))
            query = query.Where(u => u.Status == status);
        if (!string.IsNullOrWhiteSpace(zone))
            query = query.Where(u => u.PropertyZone == zone);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u => u.UnitCode.Contains(term) || u.UnitNo.Contains(term) || (u.OwnerName != null && u.OwnerName.Contains(term)));
        }

        var units = await query
            .OrderBy(u => u.PropertyZone)
            .ThenBy(u => u.Floor)
            .ThenBy(u => u.UnitNo)
            .ToListAsync(cancellationToken);

        var all = await _db.PlazaUnits.AsNoTracking().Where(u => u.IsActive).ToListAsync(cancellationToken);
        ViewData["Title"] = "Unit Management";
        return View(new UnitListViewModel
        {
            Units = units,
            ZoneOptions = await _settings.GetListValuesByKeyAsync(AppSettingKeys.Zone, cancellationToken),
            StatusFilter = status,
            ZoneFilter = zone,
            SearchQuery = q,
            VacantCount = all.Count(u => u.Status == PlazaUnitStatuses.Vacant),
            RentedCount = all.Count(u => u.Status == PlazaUnitStatuses.Rented),
            SoldCount = all.Count(u => u.Status == PlazaUnitStatuses.Sold),
            UnderConstructionCount = all.Count(u => u.Status == PlazaUnitStatuses.UnderConstruction),
            ReservedCount = all.Count(u => u.Status == PlazaUnitStatuses.Reserved)
        });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.UnitsManage)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Add Unit";
        return View("Edit", new UnitEditViewModel
        {
            ZoneOptions = await _settings.GetListValuesByKeyAsync(AppSettingKeys.Zone, cancellationToken)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.UnitsManage)]
    public async Task<IActionResult> Create(UnitEditViewModel model, CancellationToken cancellationToken)
    {
        await ValidateUnitAsync(model, null, cancellationToken);
        if (!ModelState.IsValid)
        {
            model.ZoneOptions = await _settings.GetListValuesByKeyAsync(AppSettingKeys.Zone, cancellationToken);
            ViewData["Title"] = "Add Unit";
            return View("Edit", model);
        }

        var unit = new PlazaUnit { CreatedAt = DateTime.UtcNow, IsActive = true };
        Apply(unit, model);
        _db.PlazaUnits.Add(unit);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", User.GetUserId(), $"Created plaza unit {unit.UnitCode}", cancellationToken);
        TempData["Success"] = $"Unit {unit.UnitCode} added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.UnitsManage)]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var unit = await _db.PlazaUnits.FirstOrDefaultAsync(u => u.Id == id && u.IsActive, cancellationToken);
        if (unit is null)
            return NotFound();

        ViewData["Title"] = "Edit Unit";
        return View(ToEditModel(unit, await _settings.GetListValuesByKeyAsync(AppSettingKeys.Zone, cancellationToken)));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.UnitsManage)]
    public async Task<IActionResult> Edit(int id, UnitEditViewModel model, CancellationToken cancellationToken)
    {
        var unit = await _db.PlazaUnits.FirstOrDefaultAsync(u => u.Id == id && u.IsActive, cancellationToken);
        if (unit is null)
            return NotFound();

        model.Id = id;
        await ValidateUnitAsync(model, id, cancellationToken);
        if (unit.Status == PlazaUnitStatuses.Rented && model.Status != PlazaUnitStatuses.Rented)
        {
            var activeLease = await _db.PlazaLeases.AnyAsync(l => l.UnitId == id && l.Status == LeaseStatuses.Active, cancellationToken);
            if (activeLease)
                ModelState.AddModelError(nameof(model.Status), "End the active lease before changing this unit away from Rented.");
        }

        if (!ModelState.IsValid)
        {
            model.ZoneOptions = await _settings.GetListValuesByKeyAsync(AppSettingKeys.Zone, cancellationToken);
            ViewData["Title"] = "Edit Unit";
            return View(model);
        }

        Apply(unit, model);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", User.GetUserId(), $"Updated plaza unit {unit.UnitCode}", cancellationToken);
        TempData["Success"] = $"Unit {unit.UnitCode} updated.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateUnitAsync(UnitEditViewModel model, int? id, CancellationToken cancellationToken)
    {
        if (!PlazaUnitStatuses.All.Contains(model.Status))
            ModelState.AddModelError(nameof(model.Status), "Choose a valid unit status.");
        if (!PlazaUnitTypes.All.Contains(model.UnitType))
            ModelState.AddModelError(nameof(model.UnitType), "Choose a valid unit type.");

        var code = model.UnitCode.Trim();
        var taken = await _db.PlazaUnits.AnyAsync(u => u.UnitCode == code && u.Id != id, cancellationToken);
        if (taken)
            ModelState.AddModelError(nameof(model.UnitCode), "This unit code is already in use.");
    }

    private static void Apply(PlazaUnit unit, UnitEditViewModel model)
    {
        unit.UnitCode = model.UnitCode.Trim();
        unit.PropertyZone = NullIfEmpty(model.PropertyZone);
        unit.Floor = NullIfEmpty(model.Floor);
        unit.Block = NullIfEmpty(model.Block);
        unit.UnitNo = model.UnitNo.Trim();
        unit.UnitType = model.UnitType;
        unit.AreaSqFt = model.AreaSqFt;
        unit.Status = model.Status;
        unit.OwnerName = NullIfEmpty(model.OwnerName);
        unit.OwnerContact = NullIfEmpty(model.OwnerContact);
        unit.Notes = NullIfEmpty(model.Notes);
    }

    private static UnitEditViewModel ToEditModel(PlazaUnit unit, IReadOnlyList<string> zones) => new()
    {
        Id = unit.Id,
        UnitCode = unit.UnitCode,
        PropertyZone = unit.PropertyZone,
        Floor = unit.Floor,
        Block = unit.Block,
        UnitNo = unit.UnitNo,
        UnitType = unit.UnitType,
        AreaSqFt = unit.AreaSqFt,
        Status = unit.Status,
        OwnerName = unit.OwnerName,
        OwnerContact = unit.OwnerContact,
        Notes = unit.Notes,
        ZoneOptions = zones
    };

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
