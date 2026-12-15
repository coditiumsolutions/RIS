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
public class ComplaintsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ComplaintWorkflow _workflow;
    private readonly ComplaintQueryService _queries;
    private readonly AppSettingsService _settings;

    public ComplaintsController(
        ApplicationDbContext db,
        ComplaintWorkflow workflow,
        ComplaintQueryService queries,
        AppSettingsService settings)
    {
        _db = db;
        _workflow = workflow;
        _queries = queries;
        _settings = settings;
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ComplaintsView)]
    public async Task<IActionResult> Index(ComplaintListViewModel filter, CancellationToken cancellationToken) =>
        View(await _queries.SearchAsync(filter, cancellationToken));

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ComplaintsManage)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new StaffCreateComplaintViewModel
        {
            Priority = ComplaintPriority.Normal
        };
        await PopulateCreateAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ComplaintsManage)]
    public async Task<IActionResult> Create(StaffCreateComplaintViewModel model, IFormFile? photo, CancellationToken cancellationToken)
    {
        await PopulateCreateAsync(model, cancellationToken);
        if (!ModelState.IsValid)
            return View(model);

        var residentId = model.ResidentId.GetValueOrDefault();
        var residentExists = residentId > 0 && await _db.Residents.AnyAsync(
            r => r.Uid == residentId && r.IsActive, cancellationToken);
        if (!residentExists)
        {
            ModelState.AddModelError(nameof(model.ResidentId), "Select an active resident.");
            return View(model);
        }

        var actor = await BuildActorAsync(cancellationToken);
        var (ok, error, complaint) = await _workflow.CreateResidentComplaintAsync(
            residentId, model, photo, actor, cancellationToken);
        if (!ok || complaint is null)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not create the complaint.");
            return View(model);
        }

        TempData["Success"] = "Complaint created.";
        return RedirectToAction(nameof(Details), new { id = complaint.Uid });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ComplaintsView)]
    public async Task<IActionResult> Details(int id, string? returnUrl, CancellationToken cancellationToken)
    {
        var entity = await _queries.GetDetailsEntityAsync(id, cancellationToken);
        if (entity is null)
            return NotFound();

        var model = ResidentPortal.Controllers.ComplaintsController.MapDetails(entity, false);
        model.ReturnUrl = NormalizeReturnUrl(returnUrl);
        if (model.CanEditCharge && model.ChargeForm.ChargeBillingYear is null)
        {
            var profile = await _db.OperatorBillingProfiles.AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == OperatorBillingProfile.SingletonId, cancellationToken);
            var month = profile?.BillingMonth ?? new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
            model.ChargeForm.ChargeBillingYear = month.Year;
            model.ChargeForm.ChargeBillingMonth = month.Month;
        }

        return View(model);
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ComplaintsReportsBasic)]
    public async Task<IActionResult> Reports(CancellationToken cancellationToken) =>
        View(await _queries.BuildReportsAsync(
            advanced: User.HasPermission(StaffPermissions.ComplaintsReportsAdvanced),
            cancellationToken));

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ComplaintsReportsAdvanced)]
    public async Task<IActionResult> ExportCsv(CancellationToken cancellationToken)
    {
        var bytes = await _queries.ExportCsvAsync(cancellationToken);
        return File(bytes, "text/csv", $"complaints-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
    }

    [HttpPost, ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ComplaintsManage)]
    public Task<IActionResult> Approve(int id, CancellationToken ct) =>
        StaffAction(id, actor => _workflow.ApproveAsync(id, actor, ct), ct);

    [HttpPost, ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ComplaintsManage)]
    public async Task<IActionResult> Decline(DeclineComplaintViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Decline reason is required.";
            return RedirectToAction(nameof(Details), new { id = model.ComplaintId });
        }
        return await StaffAction(model.ComplaintId,
            actor => _workflow.DeclineAsync(model.ComplaintId, model.Reason, actor, ct), ct);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ComplaintsManage)]
    public async Task<IActionResult> Assign(AssignComplaintViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Worker name is required.";
            return RedirectToAction(nameof(Details), new { id = model.ComplaintId });
        }
        return await StaffAction(model.ComplaintId,
            actor => _workflow.AssignAsync(model.ComplaintId, model.WorkerName, model.WorkerPhone, model.Note, actor, ct), ct);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ComplaintsManage)]
    public Task<IActionResult> StartWork(int id, CancellationToken ct) =>
        StaffAction(id, actor => _workflow.MoveStatusAsync(id, ComplaintStatus.WorkInProgress, "Work started.", actor, ct), ct);

    [HttpPost, ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ComplaintsManage)]
    public Task<IActionResult> Resolve(int id, CancellationToken ct) =>
        StaffAction(id, actor => _workflow.MoveStatusAsync(id, ComplaintStatus.Resolved, "Marked resolved.", actor, ct), ct);

    [HttpPost, ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ComplaintsManage)]
    public Task<IActionResult> Close(int id, CancellationToken ct) =>
        StaffAction(id, actor => _workflow.MoveStatusAsync(id, ComplaintStatus.Closed, "Closed by staff.", actor, ct), ct);

    [HttpPost, ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ComplaintsManage)]
    public async Task<IActionResult> Reopen(int id, CancellationToken ct)
    {
        var entity = await _queries.GetDetailsEntityAsync(id, ct);
        if (entity is null)
            return NotFound();
        var worker = string.IsNullOrWhiteSpace(entity.WorkerName) ? "Pending assignment" : entity.WorkerName;
        return await StaffAction(id,
            actor => _workflow.AssignAsync(id, worker, entity.WorkerPhone, "Reopened.", actor, ct), ct);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ComplaintsManage)]
    public async Task<IActionResult> AddNote(NoteComplaintViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Note is required.";
            return RedirectToAction(nameof(Details), new { id = model.ComplaintId });
        }
        return await StaffAction(model.ComplaintId,
            actor => _workflow.AddNoteAsync(model.ComplaintId, model.Note, actor, ct), ct);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ComplaintsManage)]
    public async Task<IActionResult> SetCharge(SetComplaintChargeViewModel model, CancellationToken ct)
    {
        var returnUrl = NormalizeReturnUrl(model.ReturnUrl);
        if (!ModelState.IsValid)
        {
            TempData["Error"] = ModelState.Values.SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                ?? "Invalid service charge.";
            return RedirectToAction(nameof(Details), new { id = model.ComplaintId, returnUrl });
        }

        var actor = await BuildActorAsync(ct);
        var (ok, error) = await _workflow.SetChargeAsync(
            model.ComplaintId,
            model.ChargeAmount,
            model.ChargeBillingYear,
            model.ChargeBillingMonth,
            actor,
            ct);
        TempData[ok ? "Success" : "Error"] = ok ? "Service charge saved." : error;

        if (ok && !string.IsNullOrWhiteSpace(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Details), new { id = model.ComplaintId, returnUrl });
    }

    private string? NormalizeReturnUrl(string? returnUrl) =>
        !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : null;

    private async Task PopulateCreateAsync(StaffCreateComplaintViewModel model, CancellationToken cancellationToken)
    {
        model.Categories = await _db.ComplaintCategories.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

        model.ProjectOptions = await _settings.GetListValuesByKeyAsync(AppSettingKeys.Projects, cancellationToken);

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

    private async Task<IActionResult> StaffAction(int id, Func<ComplaintActor, Task<(bool Ok, string? Error)>> action, CancellationToken ct, string? returnUrl = null)
    {
        var actor = await BuildActorAsync(ct);
        var (ok, error) = await action(actor);
        TempData[ok ? "Success" : "Error"] = ok ? "Complaint updated." : error;
        return RedirectToAction(nameof(Details), new { id, returnUrl = NormalizeReturnUrl(returnUrl) });
    }

    private async Task<ComplaintActor> BuildActorAsync(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var userType = User.GetStaffUserType() ?? "Staff";
        string? name = null;

        if (userId is not null)
        {
            if (string.Equals(userType, PortalRoles.Admin, StringComparison.OrdinalIgnoreCase))
            {
                name = await _db.AdminUsers.AsNoTracking()
                    .Where(a => a.Uid == userId.Value).Select(a => a.FullName).SingleOrDefaultAsync(ct);
            }
            else if (string.Equals(userType, PortalRoles.Receptionist, StringComparison.OrdinalIgnoreCase))
            {
                name = await _db.Receptionists.AsNoTracking()
                    .Where(r => r.Uid == userId.Value).Select(r => r.FullName).SingleOrDefaultAsync(ct);
            }
        }

        return new ComplaintActor
        {
            UserType = userType,
            UserId = userId,
            DisplayName = name ?? User.Identity?.Name ?? userType
        };
    }
}
