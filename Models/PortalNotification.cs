namespace ResidentPortal.Models;

public class PortalNotification
{
    public int Uid { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime PublishedAtUtc { get; set; }

    public DateTime? ExpiresAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public string? CreatedBy { get; set; }

    public bool IsVisibleToResidents(DateTime utcNow) =>
        IsActive
        && PublishedAtUtc <= utcNow
        && (ExpiresAtUtc is null || ExpiresAtUtc > utcNow);
}
