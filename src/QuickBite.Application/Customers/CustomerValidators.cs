using System.Net.Mail;
using FluentValidation;
using QuickBite.Application.Common.Validation;
using QuickBite.Domain.Common;

namespace QuickBite.Application.Customers;

internal sealed class RegisterCustomerRequestValidator : AbstractValidator<RegisterCustomerRequest>
{
    public RegisterCustomerRequestValidator()
    {
        RuleFor(c => c.FullName).RequiredText(DomainLimits.CustomerNameMaxLength);       // US-09 AC1

        // The same email test as the Customer entity. FluentValidation's EmailAddress() only checks for an "@",
        // so "a@" would pass it, reach the entity, and come back as a 500 instead of a 400.
        RuleFor(c => c.Email)
            .RequiredText(DomainLimits.CustomerEmailMaxLength)
            .Must(BeAValidEmail).WithMessage("'Email' must be a valid email address.");

        // [0-9], not \d: in .NET, \d also matches digits from other scripts, such as Arabic-Indic.
        RuleFor(c => c.Phone)
            .Must(p => p is not null && p.Trim().Length == DomainLimits.CustomerPhoneLength && p.Trim().All(char.IsAsciiDigit))
            .WithMessage($"'Phone' must be exactly {DomainLimits.CustomerPhoneLength} digits.");
    }

    private static bool BeAValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return true;   // "required" is reported by the rule above; don't report the same problem twice

        var value = email.Trim();
        return MailAddress.TryCreate(value, out var parsed) && parsed.Address == value;
    }
}
