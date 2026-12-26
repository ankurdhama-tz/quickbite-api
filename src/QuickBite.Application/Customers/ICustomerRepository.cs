using QuickBite.Domain.Customers;

namespace QuickBite.Application.Customers;

/// <summary>Declared here (Application), implemented in Infrastructure with EF Core (C2).</summary>
public interface ICustomerRepository
{
    Task<Customer?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Pass the normalized (lower-case) email, as the Customer entity stores it.</summary>
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    void Add(Customer customer);
}
