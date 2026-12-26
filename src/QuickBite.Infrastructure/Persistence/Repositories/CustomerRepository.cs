using Microsoft.EntityFrameworkCore;
using QuickBite.Application.Customers;
using QuickBite.Domain.Customers;

namespace QuickBite.Infrastructure.Persistence.Repositories;

internal sealed class CustomerRepository(QuickBiteDbContext db) : ICustomerRepository
{
    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Customers.AnyAsync(c => c.Id == id, cancellationToken);

    // Emails are stored lower-cased, so a plain equality uses the unique index directly.
    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        db.Customers.AnyAsync(c => c.Email == normalizedEmail, cancellationToken);

    public void Add(Customer customer) => db.Customers.Add(customer);
}
