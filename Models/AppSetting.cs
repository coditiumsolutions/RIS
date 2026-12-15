namespace ResidentPortal.Models;

public class AppSetting
{
    public int Uid { get; set; }

    public string SettingKey { get; set; } = string.Empty;

    public string SettingValue { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateTime UpdatedAt { get; set; }
}

public static class AppSettingKeys
{
    public const string VisitorApprovalRequired = "VisitorApprovalRequired";
    public const string MaxGuestsPerVisit = "MaxGuestsPerVisit";
    public const string ComplaintSlaUrgentHours = "ComplaintSlaUrgentHours";
    public const string ComplaintSlaNormalHours = "ComplaintSlaNormalHours";
    public const string ComplaintSlaLowHours = "ComplaintSlaLowHours";

    /// <summary>Comma/newline-separated project names for complaint Project multi-select (ConfigKey = Projects).</summary>
    public const string Projects = "Projects";

    /// <summary>Comma/newline-separated Property Zone options for residents (ConfigKey = Zone).</summary>
    public const string Zone = "Zone";

    public const string SmsEnabled = "Sms.Enabled";
    public const string SmsProviderName = "Sms.ProviderName";
    public const string SmsApiBaseUrl = "Sms.ApiBaseUrl";
    public const string SmsApiKeyProtected = "Sms.ApiKeyProtected";
    public const string SmsSenderId = "Sms.SenderId";
    public const string SmsExtraSettings = "Sms.ExtraSettings";
}
