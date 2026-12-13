using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResidentPortal.Models;
using ResidentPortal.Security;
using ResidentPortal.Services;

namespace ResidentPortal.Areas.Staff.Controllers;

[Area("Staff")]
[Authorize(Policy = AuthPolicies.StaffOnly, AuthenticationSchemes = AuthSchemes.Staff)]
[AuthorizePermission(StaffPermissions.BillingManage)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class BillingSetupController : Controller
{
    private readonly MaintenanceBillService _bills;
    private readonly AuditLogger _audit;

    public BillingSetupController(MaintenanceBillService bills, AuditLogger audit)
    {
        _bills = bills;
        _audit = audit;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var profile = await _bills.GetOrCreateOperatorProfileAsync(cancellationToken);
        return View(BillingSetupViewModel.FromProfile(profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(BillingSetupViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        await _bills.SaveOperatorProfileAsync(
            model.ToBillingMonthDate(),
            model.GenerationDate!.Value,
            model.DueDate!.Value,
            model.LateChargePercent,
            User.Identity?.Name,
            cancellationToken);

        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Updated billing setup: {model.BillingPeriodLabel}, due {model.DueDate:dd MMM yyyy}, generation {model.GenerationDate:dd MMM yyyy}",
            cancellationToken);

        TempData["Success"] = $"Billing setup saved for {model.BillingPeriodLabel}.";
        return RedirectToAction(nameof(Index));
    }
}
