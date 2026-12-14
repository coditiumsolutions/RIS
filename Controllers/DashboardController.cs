using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Models;
using ResidentPortal.Security;

namespace ResidentPortal.Controllers;

[Authorize(Policy = AuthPolicies.ResidentOnly)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _db;

    public DashboardController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var resident = await FindCurrentResidentAsync(cancellationToken);
        if (resident is null)
            return await SignOutInactiveAsync();

        return View();
    }

    private async Task<Resident?> FindCurrentResidentAsync(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null)
            return null;

        return await _db.Residents
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Uid == userId && r.IsActive, cancellationToken);
    }

    internal static ResidentProfileViewModel ToProfile(Resident resident)
    {
        var family = (resident.FamilyMembers ?? [])
            .OrderBy(m => m.CreatedAt)
            .Select(ResidentFamilyMemberListItem.FromEntity)
            .ToList();

        return new ResidentProfileViewModel
        {
            ResidentName = resident.ResidentName,
            Username = resident.Username,
            CustomerId = resident.CustomerId,
            Email = resident.Email ?? "Not provided",
            Mobile = resident.Mobile ?? "Not provided",
            UnitNo = resident.UnitNo,
            Street = resident.Street,
            Tower = resident.Tower,
            Floor = resident.Floor,
            Block = resident.Block,
            Occupancy = resident.Occupancy,
            ResidencyType = resident.ResidencyType,
            MoveInDate = resident.MoveInDate,
            OwnerName = resident.OwnerName,
            OwnerContact = resident.OwnerContact,
            LeaseEndDate = resident.LeaseEndDate,
            FamilyMemberCount = family.Count,
            FamilyMembers = family,
            IsActive = resident.IsActive,
            CreatedAt = resident.CreatedAt
        };
    }


    private async Task<IActionResult> SignOutInactiveAsync()
    {
        await HttpContext.SignOutAsync(AuthSchemes.Resident);
        return RedirectToAction("Login", "Home");
    }
}
