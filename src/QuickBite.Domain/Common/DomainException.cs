namespace QuickBite.Domain.Common;

/// <summary>
/// Parent of every expected business outcome. The global handler in the Api layer
/// treats any DomainException as "expected" and anything else as a bug (500).
/// </summary>
public abstract class DomainException : Exception
{
    protected DomainException(string message) : base(message)
    {
    }

    // Keeps the original error (e.g. the database's unique violation) for the logs, while the message stays friendly.
    protected DomainException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
