using FluentValidation;
using QuickBite.Application.Common.Sorting;

namespace QuickBite.Application.Common.Validation;

/// <summary>Small reusable rules, written once so every validator words them the same way.</summary>
public static class ValidationRules
{
    /// <summary>Required text, at most <paramref name="maxLength"/> characters after trimming (the entity trims too).</summary>
    public static IRuleBuilderOptions<T, string?> RequiredText<T>(this IRuleBuilder<T, string?> rule, int maxLength) =>
        rule
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("'{PropertyName}' is required.")
            .Must(v => v is null || v.Trim().Length <= maxLength)
            .WithMessage($"'{{PropertyName}}' must be at most {maxLength} characters.");

    /// <summary>
    /// D12: the sort field must be one of a fixed list. Matching is case-insensitive; empty means "use the default".
    /// </summary>
    public static IRuleBuilderOptions<T, string?> OneOf<T>(this IRuleBuilder<T, string?> rule, IReadOnlyList<string> allowed) =>
        rule
            .Must(v => string.IsNullOrWhiteSpace(v) || allowed.Contains(v.Trim(), StringComparer.OrdinalIgnoreCase))
            .WithMessage($"'{{PropertyName}}' must be one of: {string.Join(", ", allowed)}.");

    public static IRuleBuilderOptions<T, string?> SortDirection<T>(this IRuleBuilder<T, string?> rule) =>
        rule.OneOf(SortDirections.All);

    /// <summary>Money: more than 2 decimal places is rejected, never rounded (same rule as the Dish entity).</summary>
    public static IRuleBuilderOptions<T, decimal?> AtMostTwoDecimals<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule
            .Must(v => v is null || decimal.Round(v.Value, 2) == v.Value)
            .WithMessage("'{PropertyName}' can have at most 2 decimal places.");
}
