using FluentValidation;
using Microsoft.Extensions.Logging;
using QuickBite.Application.Common.Persistence;
using QuickBite.Domain.Common;
using QuickBite.Domain.Customers;

namespace QuickBite.Application.Customers;

public interface ICustomerService
{
    Task<CustomerResponse> RegisterAsync(RegisterCustomerRequest request, CancellationToken cancellationToken = default);
    Task<CustomerResponse> GetAsync(Guid id, CancellationToken cancellationToken = default);
}

internal sealed class CustomerService(
    ICustomerRepository customers,
    IUnitOfWork unitOfWork,
    IValidator<RegisterCustomerRequest> registerValidator,
    TimeProvider clock,
    ILogger<CustomerService> logger) : ICustomerService
{
    public async Task<CustomerResponse> RegisterAsync(RegisterCustomerRequest request, CancellationToken cancellationToken = default)
    {
        await registerValidator.ValidateAndThrowAsync(request, cancellationToken);

        // Build the entity first: it normalizes the email (trim + lower case), so the duplicate check below
        // compares exactly what the database will store. "Asha@X.com" and "asha@x.com" collide (AC2).
        var customer = Customer.Create(request.FullName!, request.Email!, request.Phone!, clock.GetUtcNow());   // AC3

        // Layer 1 (D6): a friendly check. Layer 2 is the unique index: if two sign-ups race past this check
        // at the same moment, the database rejects the second one and the unit of work turns it into a 409 too.
        if (await customers.EmailExistsAsync(customer.Email, cancellationToken))
            throw new ConflictException($"A customer with the email '{customer.Email}' is already registered.");

        customers.Add(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // The customer Id, not the email: personal data stays out of the logs.
        logger.LogInformation("Customer {CustomerId} registered", customer.Id);
        return customer.ToResponse();
    }

    public async Task<CustomerResponse> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var customer = await customers.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Customer {id} was not found.");
        return customer.ToResponse();
    }
}
