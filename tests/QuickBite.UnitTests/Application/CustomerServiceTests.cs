using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;
using QuickBite.Application.Customers;
using QuickBite.Domain.Common;
using QuickBite.Domain.Customers;
using static QuickBite.UnitTests.Domain.TestData;

namespace QuickBite.UnitTests.Application;

/// <summary>US-09 at the service level.</summary>
public class CustomerServiceTests
{
    private readonly InMemoryCustomerRepository _customers = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly CustomerService _service;

    private static readonly RegisterCustomerRequest Valid = new("Asha Rao", "asha.rao@example.com", "9876543210");

    public CustomerServiceTests()
    {
        _service = new CustomerService(
            _customers, _unitOfWork, new RegisterCustomerRequestValidator(),
            new FixedTimeProvider(Now), NullLogger<CustomerService>.Instance);
    }

    [Fact]
    public async Task Register_saves_the_customer_with_a_normalized_email_and_join_time()
    {
        var response = await _service.RegisterAsync(Valid with { Email = "  Asha.Rao@Example.COM " });

        Assert.Equal("asha.rao@example.com", response.Email);
        Assert.Equal(Now, response.JoinedAt);                  // AC3
        Assert.Single(_customers.Items);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Theory]
    [InlineData("asha.rao@example.com")]
    [InlineData("ASHA.RAO@EXAMPLE.COM")]
    [InlineData("  Asha.Rao@Example.com  ")]
    public async Task The_same_email_in_any_case_is_a_conflict(string email)
    {
        _customers.Items.Add(Customer.Create("Asha Rao", "asha.rao@example.com", "9876543210", Now));

        await Assert.ThrowsAsync<ConflictException>(() => _service.RegisterAsync(Valid with { Email = email }));   // AC2

        Assert.Single(_customers.Items);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Get_unknown_customer_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetAsync(Guid.CreateVersion7()));
    }

    public static TheoryData<RegisterCustomerRequest, string> InvalidRequests => new()
    {
        { Valid with { FullName = null }, "FullName" },        // AC1: all required
        { Valid with { Email = null }, "Email" },
        { Valid with { Phone = null }, "Phone" },
        { Valid with { Email = "a@" }, "Email" },              // passes FluentValidation's EmailAddress(), not ours
        { Valid with { Email = "Asha <asha@example.com>" }, "Email" },
        { Valid with { Phone = "987654321" }, "Phone" },       // 9 digits
        { Valid with { Phone = "98765432101" }, "Phone" },     // 11 digits
        { Valid with { Phone = "98765 4321" }, "Phone" },
        { Valid with { Phone = "٩٨٧٦٥٤٣٢١٠" }, "Phone" }       // not ASCII digits
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public void Invalid_sign_ups_name_the_wrong_field(RegisterCustomerRequest request, string field)
    {
        var result = new RegisterCustomerRequestValidator().Validate(request);

        Assert.Contains(result.Errors, e => e.PropertyName == field);
    }

    [Fact]
    public void A_missing_email_is_reported_once_not_twice()
    {
        var result = new RegisterCustomerRequestValidator().Validate(Valid with { Email = "" });

        Assert.Single(result.Errors, e => e.PropertyName == "Email");
    }

    [Fact]
    public async Task An_invalid_sign_up_saves_nothing()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _service.RegisterAsync(Valid with { Phone = "123" }));
        Assert.Empty(_customers.Items);
    }
}
