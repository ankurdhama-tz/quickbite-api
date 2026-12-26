namespace QuickBite.Domain.Common;

/// <summary>The request clashes with the current state (duplicate email, illegal status change). Mapped to HTTP 409.</summary>
public class ConflictException : DomainException
{
    public ConflictException(string message) : base(message)
    {
    }

    public ConflictException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
