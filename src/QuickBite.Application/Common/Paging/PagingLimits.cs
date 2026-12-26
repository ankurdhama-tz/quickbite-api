namespace QuickBite.Application.Common.Paging;

/// <summary>
/// Paging rules shared by every list endpoint. Request validators reject values outside these limits with a 400;
/// the paging extension also refuses them, as a last line of defence.
/// </summary>
public static class PagingLimits
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;

    // Nobody gets a million rows in one response, whatever they ask for (D9).
    public const int MaxPageSize = 100;
}
