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

    public ResidentsController(
        ApplicationDbContext db,
        PasswordService passwords,
        AuditLogger audit,
        ResidentLookupService lookup,
        BusinessTimeZone timeZone)
    {
        _db = db;
        _passwords = passwords;
        _audit = audit;
        _lookup = lookup;
        _timeZone = timeZone;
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
    public async Task<IActionResult> Index(string? q, string? occupancy, string? residencyType, CancellationToken cancellationToken)
    {
        var query = _db.Residents.AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var searchTerm = q.Trim().ToLower();
            query = query.Where(r =>
                r.ResidentName.ToLower().Contains(searchTerm) ||
                r.Username.ToLower().Contains(searchTerm) ||
                r.CustomerId.ToLower().Contains(searchTerm) ||
                (r.UnitNo != null && r.UnitNo.ToLower().Contains(searchTerm)) ||
                (r.Mobile != null && r.Mobile.Contains(searchTerm)));
        }

        if (!string.IsNullOrWhiteSpace(occupancy) && ResidentOccupancies.All.Contains(occupancy))
            query = query.Where(r => r.Occupancy == occupancy);

        if (!string.IsNullOrWhiteSpace(residencyType) && ResidentResidencyTypes.All.Contains(residencyType))
            query = query.Where(r => r.ResidencyType == residencyType);

        var residents = await query
            .OrderByDescending(r => r.CreatedAt)
            .Take(100)
            .Select(r => new ResidentListItem
            {
                Uid = r.Uid,
                ResidentName = r.ResidentName,
                Username = r.Username,
                CustomerId = r.CustomerId,
                Email = r.Email,
                Mobile = r.Mobile,
                UnitNo = r.UnitNo,
                Tower = r.Tower,
                Block = r.Block,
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
            ResidencyTypeFilter = residencyType
        };

        return View(model);
    }

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public IActionResult Create()
    {
        return View(new CreateResidentViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> Create(CreateResidentViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        var normalizedUsername = model.Username.Trim().ToLower();
        var existingUser = await _db.Residents.AnyAsync(r => r.Username.ToLower() == normalizedUsername, cancellationToken);
        if (existingUser)
        {
            ModelState.AddModelError(nameof(model.Username), "This username is already taken.");
            return View(model);
        }

        var customerId = model.CustomerId.Trim();
        var customerTaken = await _db.Residents.AnyAsync(
            r => r.CustomerId.ToLower() == customerId.ToLower(), cancellationToken);
        if (customerTaken)
        {
            ModelState.AddModelError(nameof(model.CustomerId), "This Customer ID is already assigned to another resident.");
            return View(model);
        }

        var userId = User.GetUserId();
        var resident = new Resident
        {
            ResidentName = model.ResidentName.Trim(),
            Username = model.Username.Trim(),
            CustomerId = customerId,
            PasswordHash = _passwords.Hash(model.Password),
            Email = model.Email?.Trim(),
            Mobile = model.Mobile?.Trim(),
            Mobile2 = model.Mobile2?.Trim(),
            UnitNo = model.UnitNo?.Trim(),
            Street = model.Street?.Trim(),
            Tower = model.Tower?.Trim(),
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

    [HttpGet]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var resident = await _db.Residents
            .AsNoTracking()
            .Include(r => r.FamilyMembers)
            .SingleOrDefaultAsync(r => r.Uid == id, cancellationToken);

        if (resident is null)
            return NotFound();

        return View(ToEditModel(resident));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AuthorizePermission(StaffPermissions.ResidentsManage)]
    public async Task<IActionResult> Edit(EditResidentViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await PopulateFamilyMembersAsync(model, cancellationToken);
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
            return View(model);
        }

        var customerId = model.CustomerId.Trim();
        var customerTaken = await _db.Residents.AnyAsync(
            r => r.Uid != model.Uid && r.CustomerId.ToLower() == customerId.ToLower(), cancellationToken);
        if (customerTaken)
        {
            ModelState.AddModelError(nameof(model.CustomerId), "This Customer ID is already assigned to another resident.");
            await PopulateFamilyMembersAsync(model, cancellationToken);
            return View(model);
        }

        var userId = User.GetUserId();
        var wasActive = resident.IsActive;
        resident.ResidentName = model.ResidentName.Trim();
        resident.Username = model.Username.Trim();
        resident.CustomerId = customerId;
        resident.Email = model.Email?.Trim();
        resident.Mobile = model.Mobile?.Trim();
        resident.Mobile2 = model.Mobile2?.Trim();
        resident.UnitNo = model.UnitNo?.Trim();
        resident.Street = model.Street?.Trim();
        resident.Tower = model.Tower?.Trim();
        resident.Floor = model.Floor?.Trim();
        resident.Block = model.Block?.Trim();
        resident.Occupancy = model.Occupancy;
        resident.ResidencyType = model.ResidencyType;
        resident.MoveInDate = model.MoveInDate;
        ApplyTenantFields(resident, model.ResidencyType, model.OwnerName, model.OwnerContact, model.LeaseEndDate);
        resident.Status = model.Status;
        resident.IsActive = model.IsActive;

        if (wasActive && !model.IsActive)
            resident.SecurityStamp = Guid.NewGuid().ToString("D").ToLowerInvariant();

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync(User.GetStaffUserType() ?? "Admin", userId, $"Updated resident: {resident.ResidentName} (ID: {resident.Uid})", cancellationToken);

        TempData["Success"] = $"Resident {resident.ResidentName} has been updated.";
        return RedirectToAction(nameof(Index));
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
            return RedirectToAction(nameof(Edit), new { id = model.ResidentId });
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
        return RedirectToAction(nameof(Edit), new { id = resident.Uid });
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
        return RedirectToAction(nameof(Edit), new { id = member.ResidentId });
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
        return RedirectToAction(nameof(Edit), new { id = residentId });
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
            Email = resident.Email,
            Mobile = resident.Mobile,
            Mobile2 = resident.Mobile2,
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
            Status = resident.Status,
            IsActive = resident.IsActive,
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
