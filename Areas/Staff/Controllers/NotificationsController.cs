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
public class NotificationsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly AuditLogger _audit;
    private readonly BusinessTimeZone _timeZone;

    public NotificationsController(ApplicationDbContext db, AuditLogger audit, BusinessTimeZone timeZone)
    {
        _db = db;
        _audit = audit;
        _timeZone = timeZone;
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.NotificationsView)]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var items = await _db.PortalNotifications.AsNoTracking()
            .OrderByDescending(n => n.PublishedAtUtc)
            .ThenByDescending(n => n.Uid)
            .Take(100)
            .Select(n => new NotificationListItem
            {
                Uid = n.Uid,
                Title = n.Title,
                Body = n.Body,
                IsActive = n.IsActive,
                PublishedAtUtc = n.PublishedAtUtc,
                ExpiresAtUtc = n.ExpiresAtUtc,
                CreatedBy = n.CreatedBy
            })
            .ToListAsync(cancellationToken);

        ViewData["Title"] = "Notifications";
        return View(new NotificationListViewModel { Items = items });
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.NotificationsManage)]
    public IActionResult Create()
    {
        ViewData["Title"] = "Add Notification";
        return View(new CreateNotificationViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.NotificationsManage)]
    public async Task<IActionResult> Create(CreateNotificationViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        var now = DateTime.UtcNow;
        var notification = new PortalNotification
        {
            Title = model.Title.Trim(),
            Body = model.Body.Trim(),
            IsActive = true,
            PublishedAtUtc = model.PublishNow ? now : now,
            ExpiresAtUtc = model.ExpiresOn.HasValue
                ? _timeZone.ConvertToUtc(model.ExpiresOn.Value.ToDateTime(new TimeOnly(23, 59, 59)))
                : null,
            CreatedAtUtc = now,
            CreatedBy = User.Identity?.Name
        };

        _db.PortalNotifications.Add(notification);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"Published notification: {notification.Title}",
            cancellationToken);

        TempData["Success"] = "Notification published. Residents can see it in their portal.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.NotificationsManage)]
    public async Task<IActionResult> ToggleActive(int id, CancellationToken cancellationToken)
    {
        var notification = await _db.PortalNotifications.SingleOrDefaultAsync(n => n.Uid == id, cancellationToken);
        if (notification is null)
            return NotFound();

        notification.IsActive = !notification.IsActive;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(
            User.GetStaffUserType() ?? "Admin",
            User.GetUserId(),
            $"{(notification.IsActive ? "Activated" : "Deactivated")} notification: {notification.Title}",
            cancellationToken);

        TempData["Success"] = notification.IsActive ? "Notification is visible to residents." : "Notification hidden from residents.";
        return RedirectToAction(nameof(Index));
    }
}
