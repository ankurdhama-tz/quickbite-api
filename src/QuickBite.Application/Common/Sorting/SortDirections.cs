namespace QuickBite.Application.Common.Sorting;

/// <summary>The only accepted values for a list's sortDirection parameter.</summary>
public static class SortDirections
{
    public const string Ascending = "asc";
    public const string Descending = "desc";

    public static readonly IReadOnlyList<string> All = [Ascending, Descending];

    public static bool IsDescending(string? direction) =>
        string.Equals(direction, Descending, StringComparison.OrdinalIgnoreCase);
}
