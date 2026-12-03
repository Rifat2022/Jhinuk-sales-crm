using System.Text.RegularExpressions;

namespace Jhinuk.Domain.Common;

/// <summary>Raised when a business rule is violated. <see cref="Code"/> is a stable machine-readable identifier.</summary>
public class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public static class Guard
{
    public static string NotEmpty(string? value, string field, int maxLength = 500)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("validation.required", $"{field} is required.");
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException("validation.too_long", $"{field} must be at most {maxLength} characters.");
        return trimmed;
    }

    public static string? Optional(string? value, string field, int maxLength = 500)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException("validation.too_long", $"{field} must be at most {maxLength} characters.");
        return trimmed;
    }
}

/// <summary>Normalises contact data so duplicates can be found regardless of formatting.</summary>
public static partial class ContactNormalizer
{
    /// <summary>Bangladeshi numbers become 01XXXXXXXXX; others keep their digits with a leading +.</summary>
    public static string? Phone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = NonDigits().Replace(phone, string.Empty);
        if (digits.Length == 0) return null;
        if (digits.StartsWith("880") && digits.Length == 13) return "0" + digits[3..];
        if (digits.StartsWith("88") && digits.Length == 13) return digits[2..];
        if (digits.Length == 10 && digits.StartsWith('1')) return "0" + digits;
        return digits.Length == 11 && digits.StartsWith("01") ? digits : "+" + digits;
    }

    /// <summary>Lower-cased URL without scheme, "www.", query string or trailing slash.</summary>
    public static string? Url(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var u = url.Trim().ToLowerInvariant();
        u = SchemeAndWww().Replace(u, string.Empty);
        var cut = u.IndexOfAny(['?', '#']);
        if (cut >= 0) u = u[..cut];
        u = u.TrimEnd('/');
        foreach (var alias in (string[])["m.facebook.com", "web.facebook.com", "mbasic.facebook.com"])
            if (u.StartsWith(alias)) u = "facebook.com" + u[alias.Length..];
        return u.Length == 0 ? null : u;
    }

    public static string? Email(string? email) => string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

    [GeneratedRegex(@"\D")]
    private static partial Regex NonDigits();

    [GeneratedRegex(@"^(https?://)?(www\.)?")]
    private static partial Regex SchemeAndWww();
}
