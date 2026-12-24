namespace QuickBite.Domain.Common;

/// <summary>The thing that was asked for does not exist. Mapped to HTTP 404.</summary>
public class NotFoundException : DomainException
{
    public NotFoundException(string message) : base(message)
    {
    }
}
