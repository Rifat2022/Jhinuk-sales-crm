using Jhinuk.Application.Common.Exceptions;

namespace Jhinuk.Application.Settings;

/// <summary>Marks a setting value that must never be returned by the API (only masked).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SecretSettingAttribute : Attribute;

/// <summary>Base class for typed settings groups stored as JSON documents.</summary>
public abstract class SettingsGroup
{
    public const string SecretMask = "********";
}

public sealed class GeneralSettings : SettingsGroup
{
    public string CompanyName { get; set; } = "Jhinuk";
    public string? LogoUrl { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Address { get; set; }
    public string TimeZone { get; set; } = "Asia/Dhaka";
}

public sealed class SecuritySettings : SettingsGroup
{
    public int PasswordMinLength { get; set; } = 8;
    public bool RequireDigit { get; set; } = true;
    public bool RequireUppercase { get; set; }
    public bool RequireNonAlphanumeric { get; set; }
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
    public int MaxFailedLoginAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
    /// <summary>Customers may create their own account (email or mobile OTP). Employees are always created by an admin.</summary>
    public bool AllowCustomerSelfRegistration { get; set; } = true;
    public bool OtpLoginEnabled { get; set; } = true;
    public int OtpLength { get; set; } = 6;
    public int OtpExpiryMinutes { get; set; } = 5;
    public int OtpMaxAttempts { get; set; } = 5;
    /// <summary>Maximum signed-in devices per user; the oldest session is ended when exceeded. 0 = unlimited.</summary>
    public int MaxActiveSessionsPerUser { get; set; } = 10;
}

public sealed class SocialLoginSettings : SettingsGroup
{
    public bool GoogleEnabled { get; set; }
    /// <summary>OAuth client id(s) of the web and Android apps, comma separated. ID tokens must be issued for one of them.</summary>
    public string? GoogleClientIds { get; set; }
    public bool FacebookEnabled { get; set; }
    public string? FacebookAppId { get; set; }
    [SecretSetting] public string? FacebookAppSecret { get; set; }
}

public sealed class EmailSettings : SettingsGroup
{
    public bool Enabled { get; set; }
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string? Username { get; set; }
    [SecretSetting] public string? Password { get; set; }
    public string? SenderEmail { get; set; }
    public string SenderName { get; set; } = "Jhinuk CRM";
}

public sealed class SmsSettings : SettingsGroup
{
    public bool Enabled { get; set; }
    /// <summary>
    /// HTTP GET URL of the SMS gateway with placeholders {apiKey}, {senderId}, {to}, {message}; works with most
    /// Bangladeshi gateways, e.g. https://bulksmsbd.net/api/smsapi?api_key={apiKey}&amp;senderid={senderId}&amp;number={to}&amp;message={message}
    /// </summary>
    public string? UrlTemplate { get; set; }
    [SecretSetting] public string? ApiKey { get; set; }
    public string? SenderId { get; set; }
}

public sealed class ApifySettings : SettingsGroup
{
    [SecretSetting] public string? ApiToken { get; set; }
    public string BaseUrl { get; set; } = "https://api.apify.com/v2";
    /// <summary>Default actors per preset, shown in the import screen.</summary>
    public string FacebookPagesActor { get; set; } = "apify/facebook-pages-scraper";
    public string InstagramProfilesActor { get; set; } = "apify/instagram-profile-scraper";
    public string GoogleMapsActor { get; set; } = "compass/crawler-google-places";
    public string TiktokProfilesActor { get; set; } = "clockworks/tiktok-profile-scraper";
    public int MaxItemsPerImport { get; set; } = 1000;
}

public sealed class CrmSettings : SettingsGroup
{
    /// <summary>New leads without an assignee go to employees in turn (only users with the Moderator role).</summary>
    public bool AutoAssignRoundRobin { get; set; }
    public int DefaultReminderMinutes { get; set; } = 15;
    /// <summary>Scheduled follow-ups this many hours past their time are marked missed.</summary>
    public int MarkMissedAfterHours { get; set; } = 24;
    /// <summary>Block creating a lead whose phone or page link already exists.</summary>
    public bool BlockDuplicates { get; set; } = true;
    public string CurrencyCode { get; set; } = "BDT";
}

public static class SettingGroupRegistry
{
    public static readonly IReadOnlyDictionary<string, Type> Groups = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
    {
        ["General"] = typeof(GeneralSettings),
        ["Security"] = typeof(SecuritySettings),
        ["SocialLogin"] = typeof(SocialLoginSettings),
        ["Email"] = typeof(EmailSettings),
        ["Sms"] = typeof(SmsSettings),
        ["Apify"] = typeof(ApifySettings),
        ["Crm"] = typeof(CrmSettings)
    };

    public static string NameOf<T>() => Groups.First(g => g.Value == typeof(T)).Key;
}

internal static class SettingsValidator
{
    public static void Validate(object settings)
    {
        var errors = new Dictionary<string, string[]>();
        switch (settings)
        {
            case GeneralSettings g when string.IsNullOrWhiteSpace(g.CompanyName):
                errors["companyName"] = ["Company name is required."];
                break;
            case SecuritySettings s:
                if (s.PasswordMinLength is < 6 or > 64) errors["passwordMinLength"] = ["Must be between 6 and 64."];
                if (s.AccessTokenMinutes is < 5 or > 120) errors["accessTokenMinutes"] = ["Must be between 5 and 120."];
                if (s.RefreshTokenDays is < 1 or > 180) errors["refreshTokenDays"] = ["Must be between 1 and 180."];
                if (s.MaxFailedLoginAttempts is < 3 or > 20) errors["maxFailedLoginAttempts"] = ["Must be between 3 and 20."];
                if (s.OtpLength is < 4 or > 8) errors["otpLength"] = ["Must be between 4 and 8."];
                if (s.OtpExpiryMinutes is < 1 or > 30) errors["otpExpiryMinutes"] = ["Must be between 1 and 30."];
                if (s.MaxActiveSessionsPerUser is < 0 or > 100) errors["maxActiveSessionsPerUser"] = ["Must be between 0 and 100."];
                break;
            case EmailSettings e when e.Enabled && (string.IsNullOrWhiteSpace(e.SmtpHost) || string.IsNullOrWhiteSpace(e.SenderEmail)):
                errors["smtpHost"] = ["SMTP host and sender email are required when email is enabled."];
                break;
            case SmsSettings sms when sms.Enabled && (string.IsNullOrWhiteSpace(sms.UrlTemplate) || !sms.UrlTemplate.Contains("{to}") || !sms.UrlTemplate.Contains("{message}")):
                errors["urlTemplate"] = ["The URL template must contain {to} and {message}."];
                break;
            case ApifySettings a when a.MaxItemsPerImport is < 1 or > 20000:
                errors["maxItemsPerImport"] = ["Must be between 1 and 20000."];
                break;
            case CrmSettings c when c.DefaultReminderMinutes is < 0 or > 1440:
                errors["defaultReminderMinutes"] = ["Must be between 0 and 1440."];
                break;
        }

        if (errors.Count > 0) throw new RequestValidationException(errors);
    }
}
