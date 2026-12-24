namespace QuickBite.Domain.Common;

/// <summary>
/// The request is well formed but a business rule blocks it (restaurant closed, dish unavailable).
/// Mapped to HTTP 422. <see cref="Details"/> lists the offending items (US-10 AC6).
/// </summary>
public class BusinessRuleException : DomainException
{
    public IReadOnlyList<string> Details { get; }

    public BusinessRuleException(string message, IEnumerable<string>? details = null) : base(message)
    {
        Details = details?.ToList() ?? [];
    }
}
