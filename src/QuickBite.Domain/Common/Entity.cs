namespace QuickBite.Domain.Common;

/// <summary>
/// Base class for everything that has an identity. The Id is a Guid created in code
/// (not by the database), so an entity has its identity before it is ever saved.
/// </summary>
public abstract class Entity
{
    public Guid Id { get; protected set; }
}
