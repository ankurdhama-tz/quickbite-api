using System.Net.Mail;
using QuickBite.Domain.Common;

namespace QuickBite.Domain.Customers;

public class Customer : Entity
{
    public string FullName { get; private set; } = string.Empty;

    /// <summary>Always stored in lower case, so "A@x.com" and "a@X.com" are the same customer.</summary>
    public string Email { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;
    public DateTimeOffset JoinedAt { get; private set; }

    private Customer()
    {
    }

    public static Customer Create(string fullName, string email, string phone, DateTimeOffset now)
    {
        return new Customer
        {
            Id = Guid.CreateVersion7(),
            FullName = Guard.RequiredText(fullName, DomainLimits.CustomerNameMaxLength, nameof(fullName)),
            Email = NormalizeEmail(email),
            Phone = ValidatePhone(phone),
            JoinedAt = now
        };
    }

    private static string NormalizeEmail(string email)
    {
        var value = Guard.RequiredText(email, DomainLimits.CustomerEmailMaxLength, nameof(email));

        // TryCreate also accepts "Name <a@b.com>"; comparing Address with the input rejects that form.
        if (!MailAddress.TryCreate(value, out var parsed) || parsed.Address != value)
            throw new ArgumentException("Not a valid email address.", nameof(email));

        return value.ToLowerInvariant();
    }

    private static string ValidatePhone(string phone)
    {
        var value = (phone ?? string.Empty).Trim();

        if (value.Length != DomainLimits.CustomerPhoneLength || !value.All(char.IsAsciiDigit))
            throw new ArgumentException($"Phone must be exactly {DomainLimits.CustomerPhoneLength} digits.", nameof(phone));

        return value;
    }
}
