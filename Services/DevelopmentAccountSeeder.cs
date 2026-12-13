using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;
using ResidentPortal.Models;
using ResidentPortal.Security;

namespace ResidentPortal.Services;

public sealed class DevelopmentAccountSeeder
{
    private readonly ApplicationDbContext _db;
    private readonly PasswordService _passwords;
    private readonly IHostEnvironment _environment;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DevelopmentAccountSeeder> _logger;

    public DevelopmentAccountSeeder(
        ApplicationDbContext db,
        PasswordService passwords,
        IHostEnvironment environment,
        IConfiguration configuration,
        ILogger<DevelopmentAccountSeeder> logger)
    {
        _db = db;
        _passwords = passwords;
        _environment = environment;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (!_environment.IsDevelopment() || !_configuration.GetValue("Seed:Enabled", false))
            return;

        await EnsureResidentNumbersAsync(cancellationToken);
        await SeedResidentAsync(cancellationToken);
        await SeedAdminAsync(cancellationToken);
        await SeedStaffAsync(cancellationToken);
        await SeedReceptionistAsync(cancellationToken);
        await SeedTestResidentsWithDueBillsAsync(cancellationToken);
    }

    /// <summary>
    /// Ensures 20 demo residents (TEST-001…TEST-020) exist with active Services Availing due bills.
    /// Idempotent: skips existing Customer IDs and only fills missing bill templates.
    /// </summary>
    private async Task SeedTestResidentsWithDueBillsAsync(CancellationToken cancellationToken)
    {
        if (!_configuration.GetValue("Seed:TestResidents", true))
            return;

        const string password = "TestResident@2026";
        var passwordHash = _passwords.Hash(password);
        var now = DateTime.UtcNow;
        var towers = new[] { "Tower A", "Tower B", "Tower C", "Tower D" };
        var names = new[]
        {
            "Ali Hassan", "Sara Ahmed", "Bilal Khan", "Fatima Noor", "Omar Siddiqui",
            "Hina Malik", "Usman Raza", "Ayesha Iqbal", "Hamza Sheikh", "Zainab Ali",
            "Imran Qureshi", "Maryam Farooq", "Kashif Mehmood", "Nadia Hussain", "Tariq Anwar",
            "Sana Javed", "Rizwan Akhtar", "Mehwish Rauf", "Danish Butt", "Lubna Karim"
        };

        var amountByBill = new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            [DueBillNames.Electricity] = 3500m,
            [DueBillNames.Maintenance] = 1800m,
            [DueBillNames.Gas] = 1200m,
            [DueBillNames.CableNet] = 1500m,
            [DueBillNames.Services] = 800m,
            [DueBillNames.Water] = 600m,
            [DueBillNames.Grocery] = 2000m
        };

        var createdResidents = 0;
        var createdDueBills = 0;

        for (var i = 1; i <= 20; i++)
        {
            var customerId = $"TEST-{i:000}";
            var username = $"test.resident{i:00}";
            var resident = await _db.Residents.FirstOrDefaultAsync(
                r => r.CustomerId == customerId || r.Username == username,
                cancellationToken);

            if (resident is null)
            {
                resident = new Resident
                {
                    ResidentName = names[i - 1],
                    Username = username,
                    CustomerId = customerId,
                    ResidentNo = await AllocateNextResidentNoAsync(cancellationToken),
                    PasswordHash = passwordHash,
                    Email = $"test.resident{i:00}@localhost",
                    Mobile = $"0301{i:0000000}"[..11],
                    UnitNo = $"{100 + i}",
                    Tower = towers[(i - 1) % towers.Length],
                    Floor = ((i - 1) % 10 + 1).ToString(),
                    Block = ((char)('A' + (i - 1) % 4)).ToString(),
                    Street = "Demo Avenue",
                    Occupancy = ResidentOccupancies.Residing,
                    ResidencyType = i % 4 == 0 ? ResidentResidencyTypes.Tenant : ResidentResidencyTypes.Owner,
                    MoveInDate = new DateOnly(2024, 1, 1).AddMonths(i),
                    Status = ResidentStatuses.Active,
                    BillingStatus = ResidentBillingStatuses.Active,
                    FixedBillingAmount = 1800m + (i * 25m),
                    IsActive = true,
                    MustChangePassword = false,
                    SecurityStamp = Guid.NewGuid().ToString("D").ToLowerInvariant(),
                    CreatedAt = now
                };

                if (resident.ResidencyType == ResidentResidencyTypes.Tenant)
                {
                    resident.OwnerName = "Demo Owner";
                    resident.OwnerContact = "03001112222";
                    resident.LeaseEndDate = new DateOnly(2027, 12, 31);
                }

                _db.Residents.Add(resident);
                await _db.SaveChangesAsync(cancellationToken);
                createdResidents++;
            }

            var existingBillNames = await _db.ResidentDueBills.AsNoTracking()
                .Where(b => b.ResidentId == resident.Uid)
                .Select(b => b.BillName)
                .ToListAsync(cancellationToken);
            var existingSet = existingBillNames.ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var billName in DueBillNames.All)
            {
                if (existingSet.Contains(billName))
                    continue;

                var baseAmount = amountByBill[billName];
                var amount = baseAmount + ((i - 1) % 5) * 50m;
                var discount = i % 7 == 0 ? 100m : 0m;
                var total = Math.Max(0m, amount - discount);

                _db.ResidentDueBills.Add(new ResidentDueBill
                {
                    ResidentId = resident.Uid,
                    BillName = billName,
                    BillAmount = amount,
                    BillDiscount = discount,
                    BillTotal = total,
                    Status = DueBillStatuses.Active,
                    CreatedOn = now,
                    CreatedBy = "seed"
                });
                createdDueBills++;
            }

            if (createdDueBills > 0)
                await _db.SaveChangesAsync(cancellationToken);
        }

        if (createdResidents > 0 || createdDueBills > 0)
        {
            _logger.LogInformation(
                "Seeded test residents: {Residents} new residents, {DueBills} Services Availing due bills (password {Password}).",
                createdResidents,
                createdDueBills,
                password);
        }
    }

    /// <summary>
    /// Assigns RES#### ResidentNo to any resident missing a standard number.
    /// </summary>
    private async Task EnsureResidentNumbersAsync(CancellationToken cancellationToken)
    {
        var residents = await _db.Residents
            .OrderBy(r => r.Uid)
            .ToListAsync(cancellationToken);
        if (residents.Count == 0)
            return;

        var maxSeq = residents
            .Select(r => ResidentNoFormatter.TryParseSequence(r.ResidentNo))
            .Where(v => v.HasValue)
            .Select(v => v!.Value)
            .DefaultIfEmpty(0)
            .Max();

        var changed = false;
        foreach (var resident in residents)
        {
            if (ResidentNoFormatter.IsStandard(resident.ResidentNo))
                continue;

            maxSeq++;
            resident.ResidentNo = ResidentNoFormatter.Format(maxSeq);
            changed = true;
        }

        if (!changed)
            return;

        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Assigned standard RES#### ResidentNo values where missing.");
    }

    private async Task SeedResidentAsync(CancellationToken cancellationToken)
    {
        var username = FirstConfigured(
            _configuration["DemoLogin:Resident:Username"],
            _configuration["Seed:ResidentUsername"]);
        var password = FirstConfigured(
            _configuration["DemoLogin:Resident:Password"],
            _configuration["Seed:ResidentPassword"]);
        if (!TryReadCredential("resident", username, password, out var safeUsername, out var safePassword))
            return;

        var existing = await _db.Residents.FirstOrDefaultAsync(r => r.Username == safeUsername, cancellationToken);
        if (existing is not null)
        {
            if (!_passwords.Verify(existing.PasswordHash, safePassword))
            {
                existing.PasswordHash = _passwords.Hash(safePassword);
                _logger.LogInformation("Synced the development resident account password.");
            }

            existing.IsActive = true;
            existing.FailedLoginAttempts = 0;
            existing.LockoutEndUtc = null;
            existing.MustChangePassword = false;
            if (!ResidentNoFormatter.IsStandard(existing.ResidentNo))
                existing.ResidentNo = await AllocateNextResidentNoAsync(cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }

        var seedCustomerId = _configuration["Seed:ResidentCustomerId"]?.Trim();
        if (string.IsNullOrWhiteSpace(seedCustomerId))
            seedCustomerId = "SEED-" + (safeUsername.Length <= 40 ? safeUsername : safeUsername[..40]);

        _db.Residents.Add(new Resident
        {
            ResidentName = _configuration["Seed:ResidentName"]?.Trim() ?? "Resident",
            Username = safeUsername,
            CustomerId = seedCustomerId,
            ResidentNo = await AllocateNextResidentNoAsync(cancellationToken),
            PasswordHash = _passwords.Hash(safePassword),
            Email = _configuration["Seed:ResidentEmail"]?.Trim(),
            Mobile = _configuration["Seed:ResidentMobile"]?.Trim(),
            IsActive = true,
            SecurityStamp = Guid.NewGuid().ToString("D").ToLowerInvariant(),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Created the development resident account.");
    }

    private async Task<string> AllocateNextResidentNoAsync(CancellationToken cancellationToken)
    {
        var numbers = await _db.Residents.AsNoTracking()
            .Where(r => r.ResidentNo != null)
            .Select(r => r.ResidentNo!)
            .ToListAsync(cancellationToken);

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

    private async Task SeedAdminAsync(CancellationToken cancellationToken)
    {
        // Prefer DemoLogin so "Fill Admin test credentials" matches a real seeded account.
        var username = FirstConfigured(
            _configuration["DemoLogin:Admin:Username"],
            _configuration["Seed:AdminUsername"]);
        var password = FirstConfigured(
            _configuration["DemoLogin:Admin:Password"],
            _configuration["Seed:AdminPassword"]);
        if (!TryReadCredential("administrator", username, password, out var safeUsername, out var safePassword))
            return;

        var existing = await _db.AdminUsers.FirstOrDefaultAsync(a => a.Username == safeUsername, cancellationToken);
        if (existing is not null)
        {
            if (!_passwords.Verify(existing.PasswordHash, safePassword))
            {
                existing.PasswordHash = _passwords.Hash(safePassword);
                _logger.LogInformation("Synced the development administrator account password.");
            }

            existing.IsActive = true;
            existing.FailedLoginAttempts = 0;
            existing.LockoutEndUtc = null;
            existing.MustChangePassword = false;
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }

        _db.AdminUsers.Add(new AdminUser
        {
            FullName = _configuration["Seed:AdminName"]?.Trim() ?? "Test Admin",
            Username = safeUsername,
            PasswordHash = _passwords.Hash(safePassword),
            Email = _configuration["Seed:AdminEmail"]?.Trim(),
            IsActive = true,
            SecurityStamp = Guid.NewGuid().ToString("D").ToLowerInvariant(),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Created the development administrator account.");
    }

    /// <summary>
    /// Temporary Staff login as a second AdminUsers row until a dedicated Staff role/UI exists.
    /// </summary>
    private async Task SeedStaffAsync(CancellationToken cancellationToken)
    {
        var username = _configuration["DemoLogin:Staff:Username"]?.Trim();
        var password = _configuration["DemoLogin:Staff:Password"];
        if (!TryReadCredential("staff", username, password, out var safeUsername, out var safePassword))
            return;

        var existing = await _db.AdminUsers.FirstOrDefaultAsync(a => a.Username == safeUsername, cancellationToken);
        if (existing is not null)
        {
            if (!_passwords.Verify(existing.PasswordHash, safePassword))
            {
                existing.PasswordHash = _passwords.Hash(safePassword);
                _logger.LogInformation("Synced the development staff account password.");
            }

            existing.IsActive = true;
            existing.FailedLoginAttempts = 0;
            existing.LockoutEndUtc = null;
            existing.MustChangePassword = false;
            if (string.IsNullOrWhiteSpace(existing.FullName))
                existing.FullName = "Test Staff";
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }

        _db.AdminUsers.Add(new AdminUser
        {
            FullName = "Test Staff",
            Username = safeUsername,
            PasswordHash = _passwords.Hash(safePassword),
            Email = "staff@localhost",
            IsActive = true,
            SecurityStamp = Guid.NewGuid().ToString("D").ToLowerInvariant(),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Created the development staff account.");
    }

    private async Task SeedReceptionistAsync(CancellationToken cancellationToken)
    {
        var username = _configuration["DemoLogin:Receptionist:Username"]?.Trim()
            ?? _configuration["Seed:ReceptionistUsername"]?.Trim();
        var password = _configuration["DemoLogin:Receptionist:Password"]
            ?? _configuration["Seed:ReceptionistPassword"];
        if (!TryReadCredential("receptionist", username, password, out var safeUsername, out var safePassword))
            return;

        var existing = await _db.Receptionists.FirstOrDefaultAsync(r => r.Username == safeUsername, cancellationToken);
        if (existing is not null)
        {
            if (!_passwords.Verify(existing.PasswordHash, safePassword))
            {
                existing.PasswordHash = _passwords.Hash(safePassword);
                _logger.LogInformation("Synced the development receptionist account password.");
            }

            existing.IsActive = true;
            existing.FailedLoginAttempts = 0;
            existing.LockoutEndUtc = null;
            existing.MustChangePassword = false;
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }

        _db.Receptionists.Add(new Receptionist
        {
            FullName = _configuration["Seed:ReceptionistName"]?.Trim() ?? "Test Receptionist",
            Username = safeUsername,
            PasswordHash = _passwords.Hash(safePassword),
            Email = _configuration["Seed:ReceptionistEmail"]?.Trim(),
            IsActive = true,
            SecurityStamp = Guid.NewGuid().ToString("D").ToLowerInvariant(),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Created the development receptionist account.");
    }

    private static string? FirstConfigured(params string?[] values)
    {
        foreach (var value in values)
        {
            var trimmed = value?.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed))
                return trimmed;
        }

        return null;
    }

    private bool TryReadCredential(string accountLabel, string? username, string? password, out string safeUsername, out string safePassword)
    {
        safeUsername = username ?? string.Empty;
        safePassword = password ?? string.Empty;

        if (string.IsNullOrWhiteSpace(safeUsername) || string.IsNullOrWhiteSpace(safePassword))
        {
            _logger.LogWarning(
                "Skipped the development {AccountLabel} account because its username or password is not configured in user secrets.",
                accountLabel);
            return false;
        }

        if (safePassword.Length < 4)
        {
            _logger.LogWarning(
                "Skipped the development {AccountLabel} account because the configured password is shorter than 4 characters.",
                accountLabel);
            return false;
        }

        return true;
    }
}
