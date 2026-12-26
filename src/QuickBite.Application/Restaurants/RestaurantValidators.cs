using FluentValidation;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Common.Validation;
using QuickBite.Domain.Common;

namespace QuickBite.Application.Restaurants;

internal sealed class CreateRestaurantRequestValidator : AbstractValidator<CreateRestaurantRequest>
{
    public CreateRestaurantRequestValidator()
    {
        RuleFor(r => r.Name).RequiredText(DomainLimits.RestaurantNameMaxLength);   // US-01 AC1
        RuleFor(r => r.City).RequiredText(DomainLimits.CityMaxLength);
    }
}

internal sealed class SetRestaurantStatusRequestValidator : AbstractValidator<SetRestaurantStatusRequest>
{
    public SetRestaurantStatusRequestValidator()
    {
        RuleFor(r => r.IsOpen).NotNull().WithMessage("'Is Open' is required (true or false).");
    }
}

internal sealed class RestaurantListQueryValidator : AbstractValidator<RestaurantListQuery>
{
    public RestaurantListQueryValidator()
    {
        Include(new PagedQueryValidator());
        RuleFor(q => q.City).MaximumLength(DomainLimits.CityMaxLength);
        RuleFor(q => q.SortBy).OneOf(RestaurantSortFields.All);                    // US-02 AC2
        RuleFor(q => q.SortDirection).SortDirection();
    }
}
