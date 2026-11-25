namespace Game.Application.Common.Security;

/// <summary>
/// Утиліта маскування чутливих та персональних даних перед записом у журнали подій.
/// Гарантує відсутність відкритих паролів, токенів, ключів шифрування та повних PII у логах.
/// </summary>
public static class SensitiveDataMasker
{
    private static readonly string[] SensitiveKeyMarkers =
    [
        "password",
        "secret",
        "token",
        "authorization",
        "sessionkey",
        "privatekey",
        "apikey",
        "connectionstring"
    ];

    /// <summary>
    /// Маскує адресу електронної пошти (напр. "vlad@example.com" -> "v***@example.com").
    /// </summary>
    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return "[empty]";
        }

        var trimmed = email.Trim();
        int atIndex = trimmed.IndexOf('@');
        if (atIndex <= 0 || atIndex == trimmed.Length - 1)
        {
            return "***";
        }

        string localPart = trimmed[..atIndex];
        string domainPart = trimmed[(atIndex + 1)..];
        string visiblePrefix = localPart.Length <= 2
            ? localPart[..1]
            : localPart[..2];

        return $"{visiblePrefix}***@{domainPart}";
    }

    /// <summary>
    /// Перевіряє, чи містить назва поля ознаки чутливих даних або автентифікаційних секретів.
    /// </summary>
    public static bool IsSensitiveFieldName(string? fieldName)
    {
        if (string.IsNullOrWhiteSpace(fieldName))
        {
            return false;
        }

        string normalized = fieldName.Trim().ToLowerInvariant();
        foreach (string marker in SensitiveKeyMarkers)
        {
            if (normalized.Contains(marker, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Санітизує значення поля, якщо його назва належить до категорії чутливих секретів.
    /// </summary>
    public static string SanitizeValue(string fieldName, string? value)
    {
        if (IsSensitiveFieldName(fieldName))
        {
            return "[REDACTED]";
        }

        return value ?? string.Empty;
    }
}
