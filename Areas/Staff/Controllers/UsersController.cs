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
[AuthorizePermission(StaffPermissions.StaffManage)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class UsersController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly PasswordService _passwords;
    private readonly AuditLogger _audit;

    public UsersController(ApplicationDbContext db, PasswordService passwords, AuditLogger audit)
    {
        _db = db;
        _passwords = passwords;
        _audit = audit;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var admins = await _db.AdminUsers
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new AdminUserListItem
            {
                Uid = a.Uid,
                FullName = a.FullName,
                Username = a.Username,
                Email = a.Email,
                IsActive = a.IsActive,
                CreatedAt = a.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var receptionists = await _db.Receptionists
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new ReceptionistListItem
            {
                Uid = r.Uid,
                FullName = r.FullName,
                Username = r.Username,
                Email = r.Email,
                IsActive = r.IsActive,
                CreatedAt = r.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return View(new UserListViewModel
        {
            Admins = admins,
            Receptionists = receptionists,
            TotalAdminCount = admins.Count,
            TotalReceptionistCount = receptionists.Count
        });
    }

    // ---------- Administrators ----------

    [HttpGet]
    public IActionResult CreateAdmin() => View(new CreateAdminViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateAdmin(CreateAdminViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        if (await UsernameTakenAsync(model.Username, excludeAdminId: null, excludeReceptionistId: null, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.Username), "This username is already taken.");
            return View(model);
        }

        var admin = new AdminUser
        {
            FullName = model.FullName.Trim(),
            Username = model.Username.Trim(),
            PasswordHash = _passwords.Hash(model.Password),
            Email = NormalizeEmail(model.Email),
            IsActive = true,
            MustChangePassword = true,
            SecurityStamp = NewStamp(),
            CreatedAt = DateTime.UtcNow
        };

        _db.AdminUsers.Add(admin);
        await _db.SaveChangesAsync(cancellationToken);
        await AuditAsync($"Created administrator: {admin.FullName} ({admin.Username})", cancellationToken);

        TempData["Success"] = $"Administrator {admin.FullName} has been created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> EditAdmin(int id, CancellationToken cancellationToken)
    {
        var admin = await _db.AdminUsers.AsNoTracking().SingleOrDefaultAsync(a => a.Uid == id, cancellationToken);
        if (admin is null)
            return NotFound();

        return View(new EditAdminViewModel
        {
            Uid = admin.Uid,
            FullName = admin.FullName,
            Username = admin.Username,
            Email = admin.Email,
            IsActive = admin.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditAdmin(EditAdminViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        var admin = await _db.AdminUsers.FindAsync([model.Uid], cancellationToken);
        if (admin is null)
            return NotFound();

        if (await UsernameTakenAsync(model.Username, excludeAdminId: model.Uid, excludeReceptionistId: null, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.Username), "This username is already taken.");
            return View(model);
        }

        if (IsCurrentAdmin(admin.Uid) && !model.IsActive)
        {
            ModelState.AddModelError(nameof(model.IsActive), "You cannot deactivate your own account.");
            return View(model);
        }

        var wasActive = admin.IsActive;
        admin.FullName = model.FullName.Trim();
        admin.Username = model.Username.Trim();
        admin.Email = NormalizeEmail(model.Email);
        admin.IsActive = model.IsActive;
        if (wasActive && !model.IsActive)
            admin.SecurityStamp = NewStamp();

        await _db.SaveChangesAsync(cancellationToken);
        await AuditAsync($"Updated administrator: {admin.FullName} (ID: {admin.Uid})", cancellationToken);

        TempData["Success"] = $"Administrator {admin.FullName} has been updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ResetAdminPassword(int id, CancellationToken cancellationToken)
    {
        var admin = await _db.AdminUsers.AsNoTracking().SingleOrDefaultAsync(a => a.Uid == id, cancellationToken);
        if (admin is null)
            return NotFound();

        return View("ResetPassword", new ResetUserPasswordViewModel
        {
            Uid = admin.Uid,
            UserName = admin.FullName,
            UserType = "Admin"
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetAdminPassword(ResetUserPasswordViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View("ResetPassword", model);

        var admin = await _db.AdminUsers.FindAsync([model.Uid], cancellationToken);
        if (admin is null)
            return NotFound();

        admin.PasswordHash = _passwords.Hash(model.NewPassword);
        admin.MustChangePassword = model.MustChangePassword;
        admin.SecurityStamp = NewStamp();
        await _db.SaveChangesAsync(cancellationToken);
        await AuditAsync($"Reset password for administrator: {admin.FullName} (ID: {admin.Uid})", cancellationToken);

        TempData["Success"] = $"Password for {admin.FullName} has been reset.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAdminStatus(int id, CancellationToken cancellationToken)
    {
        var admin = await _db.AdminUsers.FindAsync([id], cancellationToken);
        if (admin is null)
            return NotFound();

        if (IsCurrentAdmin(admin.Uid) && admin.IsActive)
        {
            TempData["Error"] = "You cannot deactivate your own account.";
            return RedirectToAction(nameof(Index));
        }

        admin.IsActive = !admin.IsActive;
        if (!admin.IsActive)
            admin.SecurityStamp = NewStamp();

        await _db.SaveChangesAsync(cancellationToken);
        var action = admin.IsActive ? "activated" : "deactivated";
        await AuditAsync($"Administrator {action}: {admin.FullName} (ID: {admin.Uid})", cancellationToken);
        TempData["Success"] = $"Administrator {admin.FullName} has been {action}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAdmin(int id, CancellationToken cancellationToken)
    {
        var admin = await _db.AdminUsers.FindAsync([id], cancellationToken);
        if (admin is null)
            return NotFound();

        if (IsCurrentAdmin(admin.Uid))
        {
            TempData["Error"] = "You cannot delete your own account.";
            return RedirectToAction(nameof(Index));
        }

        var adminCount = await _db.AdminUsers.CountAsync(cancellationToken);
        if (adminCount <= 1)
        {
            TempData["Error"] = "Cannot delete the last administrator account.";
            return RedirectToAction(nameof(Index));
        }

        var name = admin.FullName;
        _db.AdminUsers.Remove(admin);
        await _db.SaveChangesAsync(cancellationToken);
        await AuditAsync($"Deleted administrator: {name} (ID: {id})", cancellationToken);
        TempData["Success"] = $"Administrator {name} has been deleted.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Receptionists ----------

    [HttpGet]
    public IActionResult CreateReceptionist() => View(new CreateReceptionistViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateReceptionist(CreateReceptionistViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        if (await UsernameTakenAsync(model.Username, excludeAdminId: null, excludeReceptionistId: null, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.Username), "This username is already taken.");
            return View(model);
        }

        var receptionist = new Receptionist
        {
            FullName = model.FullName.Trim(),
            Username = model.Username.Trim(),
            PasswordHash = _passwords.Hash(model.Password),
            Email = NormalizeEmail(model.Email),
            IsActive = true,
            MustChangePassword = true,
            SecurityStamp = NewStamp(),
            CreatedAt = DateTime.UtcNow
        };

        _db.Receptionists.Add(receptionist);
        await _db.SaveChangesAsync(cancellationToken);
        await AuditAsync($"Created receptionist: {receptionist.FullName} ({receptionist.Username})", cancellationToken);

        TempData["Success"] = $"Receptionist {receptionist.FullName} has been created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> EditReceptionist(int id, CancellationToken cancellationToken)
    {
        var receptionist = await _db.Receptionists.AsNoTracking().SingleOrDefaultAsync(r => r.Uid == id, cancellationToken);
        if (receptionist is null)
            return NotFound();

        return View(new EditReceptionistViewModel
        {
            Uid = receptionist.Uid,
            FullName = receptionist.FullName,
            Username = receptionist.Username,
            Email = receptionist.Email,
            IsActive = receptionist.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditReceptionist(EditReceptionistViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        var receptionist = await _db.Receptionists.FindAsync([model.Uid], cancellationToken);
        if (receptionist is null)
            return NotFound();

        if (await UsernameTakenAsync(model.Username, excludeAdminId: null, excludeReceptionistId: model.Uid, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.Username), "This username is already taken.");
            return View(model);
        }

        var wasActive = receptionist.IsActive;
        receptionist.FullName = model.FullName.Trim();
        receptionist.Username = model.Username.Trim();
        receptionist.Email = NormalizeEmail(model.Email);
        receptionist.IsActive = model.IsActive;
        if (wasActive && !model.IsActive)
            receptionist.SecurityStamp = NewStamp();

        await _db.SaveChangesAsync(cancellationToken);
        await AuditAsync($"Updated receptionist: {receptionist.FullName} (ID: {receptionist.Uid})", cancellationToken);

        TempData["Success"] = $"Receptionist {receptionist.FullName} has been updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ResetReceptionistPassword(int id, CancellationToken cancellationToken)
    {
        var receptionist = await _db.Receptionists.AsNoTracking().SingleOrDefaultAsync(r => r.Uid == id, cancellationToken);
        if (receptionist is null)
            return NotFound();

        return View("ResetPassword", new ResetUserPasswordViewModel
        {
            Uid = receptionist.Uid,
            UserName = receptionist.FullName,
            UserType = "Receptionist"
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetReceptionistPassword(ResetUserPasswordViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View("ResetPassword", model);

        var receptionist = await _db.Receptionists.FindAsync([model.Uid], cancellationToken);
        if (receptionist is null)
            return NotFound();

        receptionist.PasswordHash = _passwords.Hash(model.NewPassword);
        receptionist.MustChangePassword = model.MustChangePassword;
        receptionist.SecurityStamp = NewStamp();
        await _db.SaveChangesAsync(cancellationToken);
        await AuditAsync($"Reset password for receptionist: {receptionist.FullName} (ID: {receptionist.Uid})", cancellationToken);

        TempData["Success"] = $"Password for {receptionist.FullName} has been reset.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleReceptionistStatus(int id, CancellationToken cancellationToken)
    {
        var receptionist = await _db.Receptionists.FindAsync([id], cancellationToken);
        if (receptionist is null)
            return NotFound();

        receptionist.IsActive = !receptionist.IsActive;
        if (!receptionist.IsActive)
            receptionist.SecurityStamp = NewStamp();

        await _db.SaveChangesAsync(cancellationToken);
        var action = receptionist.IsActive ? "activated" : "deactivated";
        await AuditAsync($"Receptionist {action}: {receptionist.FullName} (ID: {receptionist.Uid})", cancellationToken);
        TempData["Success"] = $"Receptionist {receptionist.FullName} has been {action}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteReceptionist(int id, CancellationToken cancellationToken)
    {
        var receptionist = await _db.Receptionists.FindAsync([id], cancellationToken);
        if (receptionist is null)
            return NotFound();

        var name = receptionist.FullName;
        _db.Receptionists.Remove(receptionist);
        await _db.SaveChangesAsync(cancellationToken);
        await AuditAsync($"Deleted receptionist: {name} (ID: {id})", cancellationToken);
        TempData["Success"] = $"Receptionist {name} has been deleted.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Helpers ----------

    private async Task<bool> UsernameTakenAsync(
        string username,
        int? excludeAdminId,
        int? excludeReceptionistId,
        CancellationToken cancellationToken)
    {
        var normalized = username.Trim().ToLowerInvariant();
        var adminTaken = await _db.AdminUsers.AnyAsync(
            a => a.Username.ToLower() == normalized && (!excludeAdminId.HasValue || a.Uid != excludeAdminId.Value),
            cancellationToken);
        if (adminTaken)
            return true;

        return await _db.Receptionists.AnyAsync(
            r => r.Username.ToLower() == normalized && (!excludeReceptionistId.HasValue || r.Uid != excludeReceptionistId.Value),
            cancellationToken);
    }

    private bool IsCurrentAdmin(int adminUid) =>
        string.Equals(User.GetStaffUserType(), PortalRoles.Admin, StringComparison.OrdinalIgnoreCase)
        && User.GetUserId() == adminUid;

    private Task AuditAsync(string message, CancellationToken cancellationToken) =>
        _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", User.GetUserId(), message, cancellationToken);

    private static string NewStamp() => Guid.NewGuid().ToString("D").ToLowerInvariant();

    private static string? NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim();
}
