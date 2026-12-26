namespace QuickBite.Domain.Common;

/// <summary>
/// Last line of defence: entities refuse invalid data even if a caller skipped validation.
/// These throw ArgumentException on purpose. The request validator should already have returned
/// a friendly 400, so reaching a guard means a programming mistake (a 500), not a user mistake.
/// </summary>
internal static class Guard
{
    public static string RequiredText(string? value, int maxLength, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A value is required.", paramName);

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new ArgumentException($"Must be at most {maxLength} characters.", paramName);

        return trimmed;
    }

    public static string? OptionalText(string? value, int maxLength, string paramName) =>
        string.IsNullOrWhiteSpace(value) ? null : RequiredText(value, maxLength, paramName);
}
