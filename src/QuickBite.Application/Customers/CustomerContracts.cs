using QuickBite.Domain.Customers;

namespace QuickBite.Application.Customers;

/// <summary>US-09. Nullable so that a missing field reaches the validator and becomes a 400.</summary>
public sealed record RegisterCustomerRequest(string? FullName, string? Email, string? Phone);

public sealed record CustomerResponse(Guid Id, string FullName, string Email, string Phone, DateTimeOffset JoinedAt);

internal static class CustomerMappings
{
    public static CustomerResponse ToResponse(this Customer c) => new(c.Id, c.FullName, c.Email, c.Phone, c.JoinedAt);
}
