using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Helpers;
using ResidentPortal.Models;
using ResidentPortal.Security;
using ResidentPortal.Services;

namespace ResidentPortal.Areas.Staff.Controllers;

[Area("Staff")]
[Authorize(Policy = AuthPolicies.StaffOnly, AuthenticationSchemes = AuthSchemes.Staff)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class ResidentsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly PasswordService _passwords;
    private readonly AuditLogger _audit;
    private readonly ResidentLookupService _lookup;
    private readonly BusinessTimeZone _timeZone;
    private readonly MaintenanceBillService _bills;
    private readonly AppSettingsService _settings;

    public ResidentsController(
        ApplicationDbContext db,
        PasswordService passwords,
        AuditLogger audit,
        ResidentLookupService lookup,
        BusinessTimeZone timeZone,
        MaintenanceBillService bills,
        AppSettingsService settings)
    {
        _db = db;
        _passwords = passwords;
        _audit = audit;
        _lookup = lookup;
        _timeZone = timeZone;
        _bills = bills;
        _settings = settings;
    }

    /// <summary>
    /// Typeahead for Walk-in (and other Staff resident pickers). Authorized like WalkIn, not Residents.Manage,
    /// so receptionists can search without resident-admin rights.
    /// </summary>
    [HttpGet]
    [AuthorizePermission(StaffPermissions.VisitorsWalkIn)]
    public async Task<IActionResult> Lookup(string? q, CancellationToken cancellationToken)
    {
        var items = await _lookup.SearchAsync(q, cancellationToken);
        return Json(items.Select(r => new
        {
            id = r.Id,
            name = r.Name,
            customerId = r.CustomerId,
            tower = r.Tower,
            towerDisplay = r.TowerDisplay,
            unitNo = r.UnitNo,
            block = r.Block,
            floor = r.Floor,
            street = r.Street,
            mobile = r.MobileMasked,
            mobileMasked = r.MobileMasked
        }));
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> Index(string? q, string? occupancy, string? residencyType, string? zone, CancellationToken cancellationToken)
    {
        var zoneOptions = await _settings.GetListValuesByKeyAsync(AppSettingKeys.Zone, cancellationToken);
        var query = _db.Residents.AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var searchTerm = q.Trim().ToLower();
            query = query.Where(r =>
                r.ResidentName.ToLower().Contains(searchTerm) ||
                r.Username.ToLower().Contains(searchTerm) ||
                r.CustomerId.ToLower().Contains(searchTerm) ||
                (r.ResidentNo != null && r.ResidentNo.ToLower().Contains(searchTerm)) ||
                (r.UnitNo != null && r.UnitNo.ToLower().Contains(searchTerm)) ||
                (r.Mobile != null && r.Mobile.Contains(searchTerm)));
        }

        if (!string.IsNullOrWhiteSpace(occupancy) && ResidentOccupancies.All.Contains(occupancy))
            query = query.Where(r => r.Occupancy == occupancy);

        if (!string.IsNullOrWhiteSpace(residencyType) && ResidentResidencyTypes.All.Contains(residencyType))
            query = query.Where(r => r.ResidencyType == residencyType);

        if (!string.IsNullOrWhiteSpace(zone)
            && zoneOptions.Any(z => string.Equals(z, zone.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            var selectedZone = zoneOptions.First(z =>
                string.Equals(z, zone.Trim(), StringComparison.OrdinalIgnoreCase));
            query = query.Where(r => r.PropertyZone == selectedZone);
        }

        var residents = await query
            .OrderByDescending(r => r.CreatedAt)
            .Take(100)
            .Select(r => new ResidentListItem
            {
                Uid = r.Uid,
                ResidentName = r.ResidentName,
                Username = r.Username,
                CustomerId = r.CustomerId,
                ResidentNo = r.ResidentNo,
                Email = r.Email,
                Mobile = r.Mobile,
                UnitNo = r.UnitNo,
                Tower = r.Tower,
                Block = r.Block,
                PropertyZone = r.PropertyZone,
                Occupancy = r.Occupancy,
                ResidencyType = r.ResidencyType,
                FamilyMemberCount = r.FamilyMembers.Count,
                Status = r.Status,
                IsActive = r.IsActive,
                CreatedAt = r.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var totalCount = await _db.Residents.CountAsync(cancellationToken);
        var activeCount = await _db.Residents.CountAsync(r => r.IsActive, cancellationToken);

        var model = new ResidentListViewModel
        {
            Residents = residents,
            TotalCount = totalCount,
            ActiveCount = activeCount,
            SearchQuery = q,
            OccupancyFilter = occupancy,
            ResidencyTypeFilter = residencyType,
            ZoneFilter = zone,
            ZoneOptions = zoneOptions
        };

        return View(model);
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> GenerateBills(string? q, CancellationToken cancellationToken)
    {
        var model = await BuildGenerateBillsViewModelAsync(q, null, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> SaveBillingProfile(GenerateResidentBillsViewModel model, CancellationToken cancellationToken)
    {
        if (!TryParseBillingMonth(model.BillingMonth, out var month))
            ModelState.AddModelError(nameof(model.BillingMonth), "Choose a valid billing month.");
        if (!model.IssueDate.HasValue)
            ModelState.AddModelError(nameof(model.IssueDate), "Issue date is required.");
        if (!model.DueDate.HasValue)
            ModelState.AddModelError(nameof(model.DueDate), "Due date is required.");
        if (model.IssueDate.HasValue && model.DueDate.HasValue && model.DueDate.Value < model.IssueDate.Value)
            ModelState.AddModelError(nameof(model.DueDate), "Due date cannot be before the issue date.");
        if (model.LateChargePercent is < 0 or > 100)
            ModelState.AddModelError(nameof(model.LateChargePercent), "Late charge must be between 0 and 100.");

        if (!ModelState.IsValid)
        {
            var invalid = await BuildGenerateBillsViewModelAsync(model.SearchQuery, model, cancellationToken);
            return View("GenerateBills", invalid);
        }

        await _bills.SaveOperatorProfileAsync(
            month,
            model.IssueDate!.Value,
            model.DueDate!.Value,
            model.LateChargePercent ?? MaintenanceBillCalculator.DefaultLateChargePercent,
            User.Identity?.Name,
            cancellationToken);

        TempData["Success"] = $"Operator billing profile saved for {month:MMMM yyyy} (due {model.DueDate:dd MMM yyyy}).";
        return RedirectToAction(nameof(GenerateBills), new { q = model.SearchQuery });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> GenerateBills(GenerateResidentBillsViewModel model, CancellationToken cancellationToken)
    {
        var selected = (model.SelectedResidentIds ?? []).Distinct().ToList();
        if (selected.Count == 0)
            ModelState.AddModelError(string.Empty, "Select at least one resident.");

        // Always use Billing Setup (OperatorBillingProfile) — never free-form dates from this form.
        var profile = await _bills.GetOrCreateOperatorProfileAsync(cancellationToken);

        if (!ModelState.IsValid)
        {
            var invalid = await BuildGenerateBillsViewModelAsync(model.SearchQuery, model, cancellationToken);
            return View(invalid);
        }

        var result = await _bills.GenerateFromDueBillsAsync(
            new DueBillGenerationRequest(
                selected,
                profile.BillingMonth,
                profile.IssueDate,
                profile.DueDate,
                profile.LateChargePercent,
                User.Identity?.Name),
            cancellationToken);

        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Generated Bills rows for {profile.BillingMonth:MMM yyyy}: {result.Created} created, {result.SkippedExisting} already existed, {result.SkippedNoDueBills} residents without due bills",
            cancellationToken);

        TempData["GeneratedCount"] = result.Created;
        TempData["Success"] = result.Created == 0
            ? $"Number of Bills Generated: 0. Nothing new for {profile.BillingMonth:MMMM yyyy}. "
              + $"{result.SkippedExisting} already existed; {result.SkippedNoDueBills} residents had no active due bills."
            : $"Number of Bills Generated: {result.Created}. "
              + $"Saved into Bills for {profile.BillingMonth:MMMM yyyy} "
              + $"(generation {profile.IssueDate:dd MMM yyyy}, due {profile.DueDate:dd MMM yyyy}). "
              + (result.SkippedExisting > 0 ? $"Skipped {result.SkippedExisting} already generated. " : "")
              + $"Total PKR {result.TotalBilled:N2}.";

        return RedirectToAction(nameof(GenerateBills), new { q = model.SearchQuery });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new CreateResidentViewModel();
        await PopulateCreateOptionsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> Create(CreateResidentViewModel model, CancellationToken cancellationToken)
    {
        await PopulateCreateOptionsAsync(model, cancellationToken);

        if (!string.IsNullOrWhiteSpace(model.PropertyZone)
            && model.ZoneOptions.Count > 0
            && !model.ZoneOptions.Contains(model.PropertyZone.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.PropertyZone), "Select a Property Zone from the configuration list.");
        }

        if (!ModelState.IsValid)
            return View(model);

        var normalizedUsername = model.Username.Trim().ToLower();
        var existingUser = await _db.Residents.AnyAsync(r => r.Username.ToLower() == normalizedUsername, cancellationToken);
        if (existingUser)
        {
            ModelState.AddModelError(nameof(model.Username), "This username is already taken.");
            return View(model);
        }

        string residentNo;
        try
        {
            residentNo = await ResolveResidentNoAsync(model.ResidentNo, excludeResidentId: null, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            ModelState.AddModelError(nameof(model.ResidentNo), "This Resident No is already assigned to another resident.");
            return View(model);
        }

        // Customer ID is no longer on the create form — default it to Resident No.
        var customerId = string.IsNullOrWhiteSpace(model.CustomerId) ? residentNo : model.CustomerId.Trim();
        var customerTaken = await _db.Residents.AnyAsync(
            r => r.CustomerId.ToLower() == customerId.ToLower(), cancellationToken);
        if (customerTaken)
        {
            ModelState.AddModelError(nameof(model.ResidentNo), "This Resident No / Customer ID is already assigned to another resident.");
            return View(model);
        }

        var zone = string.IsNullOrWhiteSpace(model.PropertyZone) ? null : model.PropertyZone.Trim();
        if (zone is not null && model.ZoneOptions.Count > 0)
        {
            zone = model.ZoneOptions.First(z =>
                string.Equals(z, zone, StringComparison.OrdinalIgnoreCase));
        }

        var userId = User.GetUserId();
        var resident = new Resident
        {
            ResidentName = model.ResidentName.Trim(),
            Username = model.Username.Trim(),
            CustomerId = customerId,
            ResidentNo = residentNo,
            PasswordHash = _passwords.Hash(model.Password),
            Email = model.Email?.Trim(),
            Mobile = model.Mobile?.Trim(),
            Mobile2 = model.Mobile2?.Trim(),
            UnitNo = model.UnitNo?.Trim(),
            Street = model.Street?.Trim(),
            Tower = model.Tower?.Trim(),
            PropertyZone = zone,
            Floor = model.Floor?.Trim(),
            Block = model.Block?.Trim(),
            Occupancy = model.Occupancy,
            ResidencyType = model.ResidencyType,
            MoveInDate = model.MoveInDate,
            Status = model.Status,
            IsActive = true,
            MustChangePassword = true,
            SecurityStamp = Guid.NewGuid().ToString("D").ToLowerInvariant(),
            CreatedAt = DateTime.UtcNow
        };
        ApplyTenantFields(resident, model.ResidencyType, model.OwnerName, model.OwnerContact, model.LeaseEndDate);

        _db.Residents.Add(resident);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", userId, $"Created resident: {resident.ResidentName} ({resident.Username})", cancellationToken);

        TempData["Success"] = $"Resident {resident.ResidentName} has been created. They must change their password on first login. You can add family members below.";
        return RedirectToAction(nameof(Edit), new { id = resident.Uid });
    }

    private async Task PopulateCreateOptionsAsync(CreateResidentViewModel model, CancellationToken cancellationToken)
    {
        model.ZoneOptions = await _settings.GetListValuesByKeyAsync(AppSettingKeys.Zone, cancellationToken);
    }

    private async Task PopulateEditOptionsAsync(EditResidentViewModel model, CancellationToken cancellationToken)
    {
        model.ZoneOptions = await _settings.GetListValuesByKeyAsync(AppSettingKeys.Zone, cancellationToken);
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> Edit(int id, string? tab, CancellationToken cancellationToken)
    {
        var resident = await _db.Residents
            .AsNoTracking()
            .Include(r => r.FamilyMembers)
            .SingleOrDefaultAsync(r => r.Uid == id, cancellationToken);

        if (resident is null)
            return NotFound();

        var model = ToEditModel(resident);
        model.ActiveTab = NormalizeEditTab(tab);
        await PopulateEditOptionsAsync(model, cancellationToken);
        await PopulateRecentBillsAsync(model, cancellationToken);
        await PopulateDueBillsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> Edit(EditResidentViewModel model, CancellationToken cancellationToken)
    {
        model.ActiveTab = NormalizeEditTab(model.ActiveTab);
        await PopulateEditOptionsAsync(model, cancellationToken);

        if (!string.IsNullOrWhiteSpace(model.PropertyZone)
            && model.ZoneOptions.Count > 0
            && !model.ZoneOptions.Contains(model.PropertyZone.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.PropertyZone), "Select a Property Zone from the configuration list.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateFamilyMembersAsync(model, cancellationToken);
            await PopulateRecentBillsAsync(model, cancellationToken);
            await PopulateDueBillsAsync(model, cancellationToken);
            return View(model);
        }

        var resident = await _db.Residents.FindAsync(new object[] { model.Uid }, cancellationToken);
        if (resident is null)
            return NotFound();

        var normalizedUsername = model.Username.Trim().ToLower();
        var existingUser = await _db.Residents.AnyAsync(r => r.Uid != model.Uid && r.Username.ToLower() == normalizedUsername, cancellationToken);
        if (existingUser)
        {
            ModelState.AddModelError(nameof(model.Username), "This username is already taken.");
            await PopulateFamilyMembersAsync(model, cancellationToken);
            await PopulateRecentBillsAsync(model, cancellationToken);
            await PopulateDueBillsAsync(model, cancellationToken);
            return View(model);
        }

        var customerId = model.CustomerId.Trim();
        var customerTaken = await _db.Residents.AnyAsync(
            r => r.Uid != model.Uid && r.CustomerId.ToLower() == customerId.ToLower(), cancellationToken);
        if (customerTaken)
        {
            ModelState.AddModelError(nameof(model.CustomerId), "This Customer ID is already assigned to another resident.");
            await PopulateFamilyMembersAsync(model, cancellationToken);
            await PopulateRecentBillsAsync(model, cancellationToken);
            await PopulateDueBillsAsync(model, cancellationToken);
            return View(model);
        }

        string residentNo;
        try
        {
            residentNo = await ResolveResidentNoAsync(model.ResidentNo, model.Uid, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            ModelState.AddModelError(nameof(model.ResidentNo), "This Resident No is already assigned to another resident.");
            await PopulateFamilyMembersAsync(model, cancellationToken);
            await PopulateRecentBillsAsync(model, cancellationToken);
            await PopulateDueBillsAsync(model, cancellationToken);
            return View(model);
        }

        var zone = string.IsNullOrWhiteSpace(model.PropertyZone) ? null : model.PropertyZone.Trim();
        if (zone is not null && model.ZoneOptions.Count > 0)
        {
            zone = model.ZoneOptions.First(z =>
                string.Equals(z, zone, StringComparison.OrdinalIgnoreCase));
        }

        var userId = User.GetUserId();
        var wasActive = resident.IsActive;
        resident.ResidentName = model.ResidentName.Trim();
        resident.Username = model.Username.Trim();
        resident.CustomerId = customerId;
        resident.ResidentNo = residentNo;
        resident.Email = model.Email?.Trim();
        resident.Mobile = model.Mobile?.Trim();
        resident.Mobile2 = model.Mobile2?.Trim();
        resident.UnitNo = model.UnitNo?.Trim();
        resident.Street = model.Street?.Trim();
        resident.Tower = model.Tower?.Trim();
        resident.PropertyZone = zone;
        resident.Floor = model.Floor?.Trim();
        resident.Block = model.Block?.Trim();
        resident.Occupancy = model.Occupancy;
        resident.ResidencyType = model.ResidencyType;
        resident.MoveInDate = model.MoveInDate;
        ApplyTenantFields(resident, model.ResidencyType, model.OwnerName, model.OwnerContact, model.LeaseEndDate);
        resident.Status = model.Status;
        resident.IsActive = model.IsActive;
        resident.FixedBillingAmount = model.FixedBillingAmount;
        resident.BillingStatus = string.IsNullOrWhiteSpace(model.BillingStatus)
            ? ResidentBillingStatuses.Active
            : model.BillingStatus.Trim();

        if (wasActive && !model.IsActive)
            resident.SecurityStamp = Guid.NewGuid().ToString("D").ToLowerInvariant();

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", userId, $"Updated resident: {resident.ResidentName} (ID: {resident.Uid})", cancellationToken);

        TempData["Success"] = $"Resident {resident.ResidentName} has been updated.";
        return RedirectToAction(nameof(Edit), new { id = resident.Uid, tab = model.ActiveTab });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> ResetPassword(int id, CancellationToken cancellationToken)
    {
        var resident = await _db.Residents
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Uid == id, cancellationToken);

        if (resident is null)
            return NotFound();

        var model = new ResetResidentPasswordViewModel
        {
            Uid = resident.Uid,
            ResidentName = resident.ResidentName
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> ResetPassword(ResetResidentPasswordViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        var resident = await _db.Residents.FindAsync(new object[] { model.Uid }, cancellationToken);
        if (resident is null)
            return NotFound();

        var userId = User.GetUserId();
        resident.PasswordHash = _passwords.Hash(model.NewPassword);
        resident.MustChangePassword = model.MustChangePassword;
        resident.SecurityStamp = Guid.NewGuid().ToString("D").ToLowerInvariant();

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", userId, $"Reset password for resident: {resident.ResidentName} (ID: {resident.Uid})", cancellationToken);

        TempData["Success"] = $"Password for {resident.ResidentName} has been reset.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> AddFamilyMember(FamilyMemberFormModel model, CancellationToken cancellationToken)
    {
        if (!ValidateFamilyMember(model))
        {
            TempData["FamilyError"] = string.Join(" ", ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .Where(m => !string.IsNullOrWhiteSpace(m)));
            return RedirectToAction(nameof(Edit), new { id = model.ResidentId, tab = "family" });
        }

        var resident = await _db.Residents.SingleOrDefaultAsync(r => r.Uid == model.ResidentId, cancellationToken);
        if (resident is null)
            return NotFound();

        var member = new ResidentFamilyMember
        {
            ResidentId = resident.Uid,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        ApplyFamilyMemberFields(member, model);
        _db.ResidentFamilyMembers.Add(member);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Added family member {member.FullName} ({member.Relationship}) to resident {resident.ResidentName} (ID: {resident.Uid})",
            cancellationToken);

        TempData["Success"] = $"Family member {member.FullName} has been added.";
        return RedirectToAction(nameof(Edit), new { id = resident.Uid, tab = "family" });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> EditFamilyMember(int id, CancellationToken cancellationToken)
    {
        var member = await _db.ResidentFamilyMembers
            .AsNoTracking()
            .Include(m => m.Resident)
            .SingleOrDefaultAsync(m => m.Uid == id, cancellationToken);
        if (member is null)
            return NotFound();

        return View(ToFamilyForm(member));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> EditFamilyMember(FamilyMemberFormModel model, CancellationToken cancellationToken)
    {
        if (!ValidateFamilyMember(model))
            return View(model);

        var member = await _db.ResidentFamilyMembers
            .Include(m => m.Resident)
            .SingleOrDefaultAsync(m => m.Uid == model.Uid, cancellationToken);
        if (member is null)
            return NotFound();

        ApplyFamilyMemberFields(member, model);
        member.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Updated family member {member.FullName} (ID: {member.Uid}) for resident {member.Resident.ResidentName}",
            cancellationToken);

        TempData["Success"] = $"Family member {member.FullName} has been updated.";
        return RedirectToAction(nameof(Edit), new { id = member.ResidentId, tab = "family" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> DeleteFamilyMember(int id, int residentId, CancellationToken cancellationToken)
    {
        var member = await _db.ResidentFamilyMembers
            .Include(m => m.Resident)
            .SingleOrDefaultAsync(m => m.Uid == id && m.ResidentId == residentId, cancellationToken);
        if (member is null)
            return NotFound();

        var name = member.FullName;
        var residentName = member.Resident.ResidentName;
        _db.ResidentFamilyMembers.Remove(member);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Removed family member {name} (ID: {id}) from resident {residentName} (ID: {residentId})",
            cancellationToken);

        TempData["Success"] = $"Family member {name} has been removed.";
        return RedirectToAction(nameof(Edit), new { id = residentId, tab = "family" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> AddDueBill(ResidentDueBillFormModel model, CancellationToken cancellationToken)
    {
        NormalizeDueBillTotals(model);
        if (!ValidateDueBill(model))
        {
            var reason = string.Join(" ", ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .Where(m => !string.IsNullOrWhiteSpace(m)));
            TempData["DueBillError"] = string.IsNullOrWhiteSpace(reason)
                ? "Record was not saved. Please check the bill details and try again."
                : $"Record was not saved. {reason}";
            return RedirectToAction(nameof(Edit), new { id = model.ResidentId, tab = "billing" });
        }

        var resident = await _db.Residents.SingleOrDefaultAsync(r => r.Uid == model.ResidentId, cancellationToken);
        if (resident is null)
        {
            TempData["DueBillError"] = "Record was not saved. Resident was not found.";
            return RedirectToAction(nameof(Index));
        }

        var duplicate = await _db.ResidentDueBills.AnyAsync(
            b => b.ResidentId == model.ResidentId && b.BillName == model.BillName, cancellationToken);
        if (duplicate)
        {
            TempData["DueBillError"] = $"Record was not saved. A bill named {model.BillName} already exists for this resident.";
            return RedirectToAction(nameof(Edit), new { id = model.ResidentId, tab = "billing" });
        }

        try
        {
            var actor = CurrentStaffDisplayName();
            var bill = new ResidentDueBill
            {
                ResidentId = resident.Uid,
                BillName = model.BillName.Trim(),
                BillAmount = model.BillAmount ?? 0m,
                BillDiscount = model.BillDiscount ?? 0m,
                BillTotal = CalculateDueBillTotal(model.BillAmount, model.BillDiscount),
                Status = model.Status,
                CreatedOn = DateTime.UtcNow,
                CreatedBy = actor
            };

            _db.ResidentDueBills.Add(bill);
            await _db.SaveChangesAsync(cancellationToken);
            await _audit.WriteAsync(
                User.GetStaffUserType() ?? "Admin",
                User.GetUserId(),
                $"Added due bill {bill.BillName} ({bill.BillTotal:N2}) for resident {resident.ResidentName} (ID: {resident.Uid})",
                cancellationToken);

            TempData["Success"] = $"Record Saved. {bill.BillName} total {bill.BillTotal:N2} has been added.";
            return RedirectToAction(nameof(Edit), new { id = resident.Uid, tab = "billing" });
        }
        catch (Exception)
        {
            TempData["DueBillError"] = "Record was not saved. A database error occurred while saving the bill.";
            return RedirectToAction(nameof(Edit), new { id = model.ResidentId, tab = "billing" });
        }
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> EditDueBill(int id, CancellationToken cancellationToken)
    {
        var bill = await _db.ResidentDueBills
            .AsNoTracking()
            .Include(b => b.Resident)
            .SingleOrDefaultAsync(b => b.Uid == id, cancellationToken);
        if (bill is null)
            return NotFound();

        return View(ToDueBillForm(bill));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> EditDueBill(ResidentDueBillFormModel model, CancellationToken cancellationToken)
    {
        NormalizeDueBillTotals(model);
        if (!ValidateDueBill(model))
            return View(model);

        var bill = await _db.ResidentDueBills
            .Include(b => b.Resident)
            .SingleOrDefaultAsync(b => b.Uid == model.Uid, cancellationToken);
        if (bill is null)
            return NotFound();

        var duplicate = await _db.ResidentDueBills.AnyAsync(
            b => b.ResidentId == bill.ResidentId && b.Uid != bill.Uid && b.BillName == model.BillName, cancellationToken);
        if (duplicate)
        {
            ModelState.AddModelError(nameof(model.BillName), $"A due bill for {model.BillName} already exists for this resident.");
            model.ResidentName = bill.Resident.ResidentName;
            model.ResidentNo = bill.Resident.ResidentNo;
            return View(model);
        }

        bill.BillName = model.BillName.Trim();
        bill.BillAmount = model.BillAmount ?? 0m;
        bill.BillDiscount = model.BillDiscount ?? 0m;
        bill.BillTotal = CalculateDueBillTotal(model.BillAmount, model.BillDiscount);
        bill.Status = model.Status;
        bill.UpdatedOn = DateTime.UtcNow;
        bill.UpdatedBy = CurrentStaffDisplayName();

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Updated due bill {bill.BillName} (ID: {bill.Uid}) for resident {bill.Resident.ResidentName}",
            cancellationToken);

        TempData["Success"] = $"Due bill {bill.BillName} has been updated.";
        return RedirectToAction(nameof(Edit), new { id = bill.ResidentId, tab = "billing" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> DeleteDueBill(int id, int residentId, CancellationToken cancellationToken)
    {
        var bill = await _db.ResidentDueBills
            .Include(b => b.Resident)
            .SingleOrDefaultAsync(b => b.Uid == id && b.ResidentId == residentId, cancellationToken);
        if (bill is null)
            return NotFound();

        var name = bill.BillName;
        var residentName = bill.Resident.ResidentName;
        _db.ResidentDueBills.Remove(bill);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Removed due bill {name} (ID: {id}) from resident {residentName} (ID: {residentId})",
            cancellationToken);

        TempData["Success"] = $"Due bill {name} has been removed.";
        return RedirectToAction(nameof(Edit), new { id = residentId, tab = "billing" });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> PrintCards(int id, int? memberId, CancellationToken cancellationToken)
    {
        var resident = await _db.Residents
            .Include(r => r.FamilyMembers)
            .SingleOrDefaultAsync(r => r.Uid == id, cancellationToken);

        if (resident is null)
            return NotFound();

        var today = _timeZone.Today;
        var members = (resident.FamilyMembers ?? [])
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.Uid)
            .ToList();

        if (memberId is int mid)
        {
            var member = members.SingleOrDefault(m => m.Uid == mid);
            if (member is null)
                return NotFound();

            if (EnsureFamilyCard(resident, member, members, today))
            {
                await _db.SaveChangesAsync(cancellationToken);
                await _audit.WriteAsync(
                    User.GetStaffUserType() ?? "Admin",
                    User.GetUserId(),
                    $"Issued resident card {member.CardNumber} for family member {member.FullName} (ID: {member.Uid})",
                    cancellationToken);
            }

            return View(new ResidentCardPrintViewModel
            {
                ResidentId = resident.Uid,
                ResidentName = resident.ResidentName,
                IsSingleCard = true,
                Cards = [ToCard(resident, member, today)]
            });
        }

        var issued = new List<string>();
        foreach (var member in members)
        {
            if (EnsureFamilyCard(resident, member, members, today))
                issued.Add($"{member.FullName} ({member.CardNumber})");
        }

        if (issued.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
            await _audit.WriteAsync(
                User.GetStaffUserType() ?? "Admin",
                User.GetUserId(),
                $"Issued resident cards for {resident.ResidentName}: {string.Join(", ", issued)}",
                cancellationToken);
        }

        var cards = new List<ResidentCardModel>(members.Count + 1)
        {
            ToCard(resident, familyMember: null, today)
        };
        cards.AddRange(members.Select(member => ToCard(resident, member, today)));

        return View(new ResidentCardPrintViewModel
        {
            ResidentId = resident.Uid,
            ResidentName = resident.ResidentName,
            IsSingleCard = false,
            Cards = cards
        });
    }

    private static bool EnsureFamilyCard(
        Resident resident,
        ResidentFamilyMember member,
        IEnumerable<ResidentFamilyMember> household,
        DateOnly today)
    {
        var existing = household
            .Where(m => m.Uid != member.Uid)
            .Select(m => m.CardNumber);
        return ResidentCardNumber.EnsureFamilyAssigned(member, resident.CustomerId, existing, today);
    }

    private ResidentCardModel ToCard(Resident resident, ResidentFamilyMember? familyMember, DateOnly today)
    {
        var isPrimary = familyMember is null;
        var fullName = isPrimary ? resident.ResidentName : familyMember!.FullName;
        var cardNumber = isPrimary
            ? ResidentCardNumber.ForPrimary(resident.CustomerId)
            : familyMember!.CardNumber ?? ResidentCardNumber.ForPrimary(resident.CustomerId);
        // Primary residents have no stored CardIssuedAt; use today's date so
        // reprinted demo cards are not already expired when MoveInDate is old.
        var issuedAt = isPrimary
            ? today
            : familyMember!.CardIssuedAt ?? today;

        return new ResidentCardModel
        {
            FullName = fullName,
            Initials = ResidentCardNumber.Initials(fullName),
            RoleLabel = ResidentCardNumber.RoleLabel(isPrimary, familyMember?.Relationship, resident.ResidentName),
            Location = ResidentCardNumber.FormatLocation(resident.UnitNo, resident.Tower, resident.Block),
            ResidencyType = string.IsNullOrWhiteSpace(resident.ResidencyType) ? null : resident.ResidencyType,
            CardNumber = cardNumber,
            IssuedAt = issuedAt,
            ValidUntil = issuedAt.AddYears(1),
            Cnic = isPrimary ? null : familyMember!.CNIC,
            QrSvg = ResidentCardQr.Svg(ResidentCardNumber.QrPayload(cardNumber, resident.CustomerId)),
            IsPrimary = isPrimary
        };
    }

    private async Task PopulateFamilyMembersAsync(EditResidentViewModel model, CancellationToken cancellationToken)
    {
        var members = await _db.ResidentFamilyMembers
            .AsNoTracking()
            .Where(m => m.ResidentId == model.Uid)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken);
        model.FamilyMembers = members.Select(ResidentFamilyMemberListItem.FromEntity).ToList();
        model.FamilyMemberCount = model.FamilyMembers.Count;
    }

    private async Task PopulateRecentBillsAsync(EditResidentViewModel model, CancellationToken cancellationToken)
    {
        model.RecentBills = await _db.MaintenanceBills
            .AsNoTracking()
            .Where(b => b.ResidentId == model.Uid)
            .OrderByDescending(b => b.BillMonth)
            .ThenBy(b => b.BillName)
            .Select(b => new ResidentBillSummaryItem
            {
                Id = b.Id,
                ResidentNo = b.ResidentNo,
                BillMonth = b.BillMonth,
                BillingYear = b.BillingYear,
                BillingMonthNumber = b.BillingMonthNumber,
                BillName = b.BillName,
                ReferenceNo = b.ReferenceNo,
                Amount = b.Amount,
                Status = b.Status,
                DueDate = b.DueDate,
                PaidAt = b.PaidAt,
                IssueDate = b.IssueDate
            })
            .ToListAsync(cancellationToken);
    }

    private async Task<GenerateResidentBillsViewModel> BuildGenerateBillsViewModelAsync(
        string? searchQuery,
        GenerateResidentBillsViewModel? posted,
        CancellationToken cancellationToken)
    {
        var profile = await _bills.GetOrCreateOperatorProfileAsync(cancellationToken);
        var month = posted is not null && TryParseBillingMonth(posted.BillingMonth, out var postedMonth)
            ? postedMonth
            : profile.BillingMonth;

        var query = _db.Residents.AsNoTracking().Where(r => r.IsActive);
        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            var term = searchQuery.Trim().ToLower();
            query = query.Where(r =>
                r.ResidentName.ToLower().Contains(term) ||
                r.CustomerId.ToLower().Contains(term) ||
                (r.ResidentNo != null && r.ResidentNo.ToLower().Contains(term)) ||
                r.Username.ToLower().Contains(term) ||
                (r.UnitNo != null && r.UnitNo.ToLower().Contains(term)) ||
                (r.Mobile != null && r.Mobile.Contains(term)));
        }

        var residents = await query
            .OrderBy(r => r.ResidentName)
            .Select(r => new
            {
                r.Uid,
                r.ResidentName,
                r.CustomerId,
                r.ResidentNo,
                r.UnitNo,
                r.Tower,
                r.BillingStatus
            })
            .ToListAsync(cancellationToken);

        var residentIds = residents.Select(r => r.Uid).ToList();

        var dueBills = await _db.ResidentDueBills.AsNoTracking()
            .Where(b => residentIds.Contains(b.ResidentId) && b.Status == DueBillStatuses.Active)
            .Select(b => new { b.ResidentId, b.BillName, b.BillTotal })
            .ToListAsync(cancellationToken);

        var generated = await _db.MaintenanceBills.AsNoTracking()
            .Where(b => b.BillMonth == month && residentIds.Contains(b.ResidentId))
            .Select(b => new { b.ResidentId, b.BillName })
            .ToListAsync(cancellationToken);

        var dueByResident = dueBills.GroupBy(b => b.ResidentId).ToDictionary(g => g.Key, g => g.ToList());
        var generatedByResident = generated.GroupBy(b => b.ResidentId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.BillName).ToHashSet(StringComparer.OrdinalIgnoreCase));

        var rows = residents.Select(r =>
        {
            dueByResident.TryGetValue(r.Uid, out var templates);
            templates ??= [];
            generatedByResident.TryGetValue(r.Uid, out var already);
            already ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var alreadyCount = templates.Count(t => already.Contains(t.BillName));

            return new GenerateResidentBillRow
            {
                ResidentId = r.Uid,
                ResidentName = r.ResidentName,
                CustomerId = r.CustomerId,
                ResidentNo = r.ResidentNo,
                UnitNo = r.UnitNo,
                Tower = r.Tower,
                BillingStatus = r.BillingStatus,
                ActiveDueBillCount = templates.Count,
                ActiveDueBillTotal = templates.Sum(t => t.BillTotal),
                DueBillSummary = templates.Count == 0
                    ? "—"
                    : string.Join(", ", templates.Select(t => $"{t.BillName} ({t.BillTotal:N0})")),
                AlreadyGeneratedCount = alreadyCount
            };
        }).ToList();

        return new GenerateResidentBillsViewModel
        {
            BillingMonth = month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            IssueDate = posted?.IssueDate ?? profile.IssueDate,
            DueDate = posted?.DueDate ?? profile.DueDate,
            LateChargePercent = posted?.LateChargePercent ?? profile.LateChargePercent,
            SearchQuery = searchQuery,
            Residents = rows,
            SelectedResidentIds = posted?.SelectedResidentIds?.ToList() ?? []
        };
    }

    private static bool TryParseBillingMonth(string? value, out DateOnly month) =>
        MaintenanceBillCalculator.TryParseMonth(value, out month);

    private async Task PopulateDueBillsAsync(EditResidentViewModel model, CancellationToken cancellationToken)
    {
        var bills = await _db.ResidentDueBills
            .AsNoTracking()
            .Where(b => b.ResidentId == model.Uid)
            .OrderBy(b => b.BillName)
            .ToListAsync(cancellationToken);
        model.DueBills = bills.Select(ResidentDueBillListItem.FromEntity).ToList();
    }

    private static string NormalizeEditTab(string? tab) =>
        string.Equals(tab, "family", StringComparison.OrdinalIgnoreCase) ? "family"
        : string.Equals(tab, "billing", StringComparison.OrdinalIgnoreCase) ? "billing"
        : string.Equals(tab, "services", StringComparison.OrdinalIgnoreCase) ? "services"
        : "details";

    private async Task<string> ResolveResidentNoAsync(string? residentNo, int? excludeResidentId, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(residentNo))
        {
            var value = residentNo.Trim().ToUpperInvariant();
            if (!await EnsureResidentNoAvailableAsync(value, excludeResidentId, cancellationToken))
                throw new InvalidOperationException("Resident No is already assigned.");
            return value;
        }

        return await AllocateNextResidentNoAsync(excludeResidentId, cancellationToken);
    }

    private async Task<string> AllocateNextResidentNoAsync(int? excludeResidentId, CancellationToken cancellationToken)
    {
        var query = _db.Residents.AsNoTracking().Where(r => r.ResidentNo != null);
        if (excludeResidentId is int id)
            query = query.Where(r => r.Uid != id);

        var numbers = await query.Select(r => r.ResidentNo!).ToListAsync(cancellationToken);
        var maxSeq = numbers
            .Select(ResidentNoFormatter.TryParseSequence)
            .Where(v => v.HasValue)
            .Select(v => v!.Value)
            .DefaultIfEmpty(0)
            .Max();

        var next = maxSeq + 1;
        while (numbers.Any(n => string.Equals(n, ResidentNoFormatter.Format(next), StringComparison.OrdinalIgnoreCase)))
            next++;

        return ResidentNoFormatter.Format(next);
    }

    private async Task<bool> EnsureResidentNoAvailableAsync(string residentNo, int? excludeResidentId, CancellationToken cancellationToken)
    {
        var query = _db.Residents.AsNoTracking()
            .Where(r => r.ResidentNo != null && r.ResidentNo.ToLower() == residentNo.ToLower());
        if (excludeResidentId is int id)
            query = query.Where(r => r.Uid != id);
        return !await query.AnyAsync(cancellationToken);
    }

    private static decimal CalculateDueBillTotal(decimal? amount, decimal? discount)
    {
        var billAmount = amount ?? 0m;
        var billDiscount = discount ?? 0m;
        var total = billAmount - billDiscount;
        return total < 0 ? 0 : total;
    }

    private static void NormalizeDueBillTotals(ResidentDueBillFormModel model)
    {
        model.BillDiscount ??= 0m;
        model.BillTotal = CalculateDueBillTotal(model.BillAmount, model.BillDiscount);
    }

    private bool ValidateDueBill(ResidentDueBillFormModel model)
    {
        if (string.IsNullOrWhiteSpace(model.BillName) || !DueBillNames.All.Contains(model.BillName))
            ModelState.AddModelError(nameof(model.BillName), "Select a valid bill name.");

        if (model.BillAmount is null)
            ModelState.AddModelError(nameof(model.BillAmount), "Bill amount is required.");
        else if (model.BillAmount < 0)
            ModelState.AddModelError(nameof(model.BillAmount), "Bill amount must be zero or greater.");

        if ((model.BillDiscount ?? 0m) < 0)
            ModelState.AddModelError(nameof(model.BillDiscount), "Discount must be zero or greater.");

        if ((model.BillDiscount ?? 0m) > (model.BillAmount ?? 0m))
            ModelState.AddModelError(nameof(model.BillDiscount), "Discount cannot exceed bill amount.");

        if (string.IsNullOrWhiteSpace(model.Status) || !DueBillStatuses.All.Contains(model.Status))
            ModelState.AddModelError(nameof(model.Status), "Select Active or Inactive status.");

        return ModelState.IsValid;
    }

    private string CurrentStaffDisplayName() =>
        User.Identity?.Name?.Trim() is { Length: > 0 } name ? name : "Staff";

    private static ResidentDueBillFormModel ToDueBillForm(ResidentDueBill bill) => new()
    {
        Uid = bill.Uid,
        ResidentId = bill.ResidentId,
        ResidentName = bill.Resident.ResidentName,
        ResidentNo = bill.Resident.ResidentNo,
        BillName = bill.BillName,
        BillAmount = bill.BillAmount,
        BillDiscount = bill.BillDiscount,
        BillTotal = bill.BillTotal,
        Status = bill.Status,
        CreatedOn = bill.CreatedOn,
        CreatedBy = bill.CreatedBy
    };

    private static EditResidentViewModel ToEditModel(Resident resident)
    {
        var family = (resident.FamilyMembers ?? [])
            .OrderBy(m => m.CreatedAt)
            .Select(ResidentFamilyMemberListItem.FromEntity)
            .ToList();

        return new EditResidentViewModel
        {
            Uid = resident.Uid,
            ResidentName = resident.ResidentName,
            Username = resident.Username,
            CustomerId = resident.CustomerId,
            ResidentNo = resident.ResidentNo,
            Email = resident.Email,
            Mobile = resident.Mobile,
            Mobile2 = resident.Mobile2,
            UnitNo = resident.UnitNo,
            Street = resident.Street,
            Tower = resident.Tower,
            PropertyZone = resident.PropertyZone,
            Floor = resident.Floor,
            Block = resident.Block,
            Occupancy = resident.Occupancy,
            ResidencyType = resident.ResidencyType,
            MoveInDate = resident.MoveInDate,
            OwnerName = resident.OwnerName,
            OwnerContact = resident.OwnerContact,
            LeaseEndDate = resident.LeaseEndDate,
            Status = resident.Status,
            IsActive = resident.IsActive,
            FixedBillingAmount = resident.FixedBillingAmount,
            BillingStatus = string.IsNullOrWhiteSpace(resident.BillingStatus)
                ? ResidentBillingStatuses.Active
                : resident.BillingStatus,
            FamilyMemberCount = family.Count,
            FamilyMembers = family
        };
    }

    private static FamilyMemberFormModel ToFamilyForm(ResidentFamilyMember member) => new()
    {
        Uid = member.Uid,
        ResidentId = member.ResidentId,
        ResidentName = member.Resident.ResidentName,
        FullName = member.FullName,
        Relationship = member.Relationship,
        Gender = member.Gender,
        DateOfBirth = member.DateOfBirth,
        CNIC = member.CNIC,
        Phone = member.Phone,
        CardNumber = member.CardNumber,
        CardIssuedAt = member.CardIssuedAt
    };

    private bool ValidateFamilyMember(FamilyMemberFormModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.Gender) && !FamilyGenders.All.Contains(model.Gender))
            ModelState.AddModelError(nameof(model.Gender), "Gender must be Male, Female, or Other.");

        return ModelState.IsValid;
    }

    private static void ApplyFamilyMemberFields(ResidentFamilyMember member, FamilyMemberFormModel model)
    {
        member.FullName = model.FullName.Trim();
        member.Relationship = model.Relationship;
        member.Gender = string.IsNullOrWhiteSpace(model.Gender) ? null : model.Gender;
        member.DateOfBirth = model.DateOfBirth;
        member.CNIC = string.IsNullOrWhiteSpace(model.CNIC) ? null : model.CNIC.Trim();
        member.Phone = string.IsNullOrWhiteSpace(model.Phone) ? null : model.Phone.Trim();
        member.CardNumber = string.IsNullOrWhiteSpace(model.CardNumber) ? null : model.CardNumber.Trim();
        member.CardIssuedAt = model.CardIssuedAt;
    }

    private static void ApplyTenantFields(
        Resident resident,
        string residencyType,
        string? ownerName,
        string? ownerContact,
        DateOnly? leaseEndDate)
    {
        if (residencyType == ResidentResidencyTypes.Tenant)
        {
            resident.OwnerName = string.IsNullOrWhiteSpace(ownerName) ? null : ownerName.Trim();
            resident.OwnerContact = string.IsNullOrWhiteSpace(ownerContact) ? null : ownerContact.Trim();
            resident.LeaseEndDate = leaseEndDate;
            return;
        }

        resident.OwnerName = null;
        resident.OwnerContact = null;
        resident.LeaseEndDate = null;
    }

}
