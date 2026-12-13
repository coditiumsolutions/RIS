using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Models;
using ResidentPortal.Security;

namespace ResidentPortal.Controllers;

[Authorize(Policy = AuthPolicies.ResidentOnly)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class NotificationsController : Controller
{
    private readonly ApplicationDbContext _db;

    public NotificationsController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var items = await _db.PortalNotifications.AsNoTracking()
            .Where(n => n.IsActive && n.PublishedAtUtc <= now
                        && (n.ExpiresAtUtc == null || n.ExpiresAtUtc > now))
            .OrderByDescending(n => n.PublishedAtUtc)
            .ThenByDescending(n => n.Uid)
            .Take(50)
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
}
