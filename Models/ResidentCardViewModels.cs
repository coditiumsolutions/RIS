namespace ResidentPortal.Models;

/// <summary>
/// Demo branding for resident ID cards. Change these values (or later move them to
/// app settings) when a client wants their own community name and contact details.
/// Visual styling lives in wwwroot/css/resident-card.css.
/// </summary>
public static class ResidentCardBranding
{
    public const string AppName = "RIS";
    public const string CommunityName = "Resident Portal";
    public const string ManagementOffice = "Management Office";
    public const string ManagementPhone = "021-0000-0000";
    public const string IfFoundText = "If found, please return to the management office.";
    public const string PropertyOfText = "This card is the property of the issuing community and must be returned on request.";
    public const string SignatureLabel = "Authorized Signature";
}

public class ResidentCardPrintViewModel
{
    public int ResidentId { get; set; }

    public string ResidentName { get; set; } = string.Empty;

    public bool IsSingleCard { get; set; }

    public IReadOnlyList<ResidentCardModel> Cards { get; set; } = [];
}

public class ResidentCardModel
{
    public string FullName { get; set; } = string.Empty;

    public string Initials { get; set; } = "?";

    public string RoleLabel { get; set; } = "Resident";

    public string Location { get; set; } = "—";

    public string? ResidencyType { get; set; }

    public string CardNumber { get; set; } = string.Empty;

    public DateOnly IssuedAt { get; set; }

    public DateOnly ValidUntil { get; set; }

    public string? Cnic { get; set; }

    public string QrSvg { get; set; } = string.Empty;

    public bool IsPrimary { get; set; }
}
