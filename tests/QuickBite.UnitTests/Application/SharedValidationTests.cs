using FluentValidation;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Common.Validation;

namespace QuickBite.UnitTests.Application;

public class SharedValidationTests
{
    private sealed record Paging(int Page, int PageSize) : IPagedQuery;

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, 100, true)]
    [InlineData(0, 20, false)]       // pages start at 1
    [InlineData(1, 0, false)]
    [InlineData(1, 101, false)]      // over the cap
    public void Paging_limits(int page, int pageSize, bool valid)
    {
        var result = new PagedQueryValidator().Validate(new Paging(page, pageSize));

        Assert.Equal(valid, result.IsValid);
    }

    // A tiny validator that uses the shared rules, so we can test them on their own.
    private sealed record Sample(string? Name, string? SortBy, string? SortDirection, decimal? Price);

    private sealed class SampleValidator : AbstractValidator<Sample>
    {
        public SampleValidator()
        {
            RuleFor(s => s.Name).RequiredText(5);
            RuleFor(s => s.SortBy).OneOf(["name", "joined"]);
            RuleFor(s => s.SortDirection).SortDirection();
            RuleFor(s => s.Price).AtMostTwoDecimals();
        }
    }

    [Theory]
    [InlineData("Dal", null, null, null, true)]
    [InlineData("  Dal  ", "NAME", "DESC", "9.99", true)]       // case-insensitive, trimmed length
    [InlineData(null, null, null, null, false)]                 // name required
    [InlineData("   ", null, null, null, false)]
    [InlineData("Dal Makhani", null, null, null, false)]        // longer than 5
    [InlineData("Dal", "colour", null, null, false)]            // D12: not on the list
    [InlineData("Dal", null, "up", null, false)]
    [InlineData("Dal", null, null, "9.999", false)]             // 3 decimals
    public void Shared_rules(string? name, string? sortBy, string? direction, string? price, bool valid)
    {
        decimal? value = price is null ? null : decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);

        var result = new SampleValidator().Validate(new Sample(name, sortBy, direction, value));

        Assert.Equal(valid, result.IsValid);
    }

    [Fact]
    public void The_sort_error_lists_the_allowed_values()
    {
        var result = new SampleValidator().Validate(new Sample("Dal", "colour", null, null));

        var error = Assert.Single(result.Errors);
        Assert.Contains("name, joined", error.ErrorMessage);
    }
}
