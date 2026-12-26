namespace QuickBite.Application.Common.Persistence;

/// <summary>
/// Saves every change made during one use case, together, in one database transaction.
/// Repositories only collect changes (Add, or modify a loaded entity); nothing is written until this is called.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
