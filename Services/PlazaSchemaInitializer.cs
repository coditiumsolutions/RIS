using Microsoft.EntityFrameworkCore;
using ResidentPortal.Data;

namespace ResidentPortal.Services;

/// <summary>Creates plaza rent tables when the SQL script has not been applied yet.</summary>
public sealed class PlazaSchemaInitializer
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<PlazaSchemaInitializer> _logger;

    public PlazaSchemaInitializer(ApplicationDbContext db, ILogger<PlazaSchemaInitializer> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task EnsureAsync(CancellationToken cancellationToken = default)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Database", "025_plaza_rent_management.sql");
        if (!File.Exists(path))
            path = Path.Combine(Directory.GetCurrentDirectory(), "Database", "025_plaza_rent_management.sql");

        if (!File.Exists(path))
        {
            _logger.LogWarning("Plaza rent schema script was not found.");
            return;
        }

        var sql = await File.ReadAllTextAsync(path, cancellationToken);
        foreach (var batch in System.Text.RegularExpressions.Regex.Split(sql, @"^\s*GO\s*$", System.Text.RegularExpressions.RegexOptions.Multiline))
        {
            var statement = batch.Trim();
            if (string.IsNullOrWhiteSpace(statement) || statement.StartsWith("PRINT ", StringComparison.OrdinalIgnoreCase))
                continue;

            await _db.Database.ExecuteSqlRawAsync(statement, cancellationToken);
        }

        _logger.LogInformation("Plaza rent schema is ready.");
    }
}
