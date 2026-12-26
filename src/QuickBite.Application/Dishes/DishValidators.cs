using FluentValidation;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Common.Validation;
using QuickBite.Domain.Common;

namespace QuickBite.Application.Dishes;

internal sealed class SaveDishRequestValidator : AbstractValidator<SaveDishRequest>
{
    public SaveDishRequestValidator()
    {
        RuleFor(d => d.Name).RequiredText(DomainLimits.DishNameMaxLength);              // US-05 AC1
        RuleFor(d => d.Description).MaximumLength(DomainLimits.DishDescriptionMaxLength);

        RuleFor(d => d.Price)
            .NotNull()
            .GreaterThan(0m)                                                             // AC2
            .LessThanOrEqualTo(DomainLimits.DishMaxPrice)
            .AtMostTwoDecimals();

        // NotNull catches a missing category; IsInEnum catches a number like 999 that isn't a real category.
        // (This is also why our enums start at 1: an unset value would be 0, which IsInEnum rejects.)
        RuleFor(d => d.Category).NotNull().IsInEnum();
    }
}

internal sealed class SetDishAvailabilityRequestValidator : AbstractValidator<SetDishAvailabilityRequest>
{
    public SetDishAvailabilityRequestValidator()
    {
        RuleFor(r => r.IsAvailable).NotNull().WithMessage("'Is Available' is required (true or false).");
    }
}

internal sealed class MenuQueryValidator : AbstractValidator<MenuQuery>
{
    public MenuQueryValidator()
    {
        Include(new PagedQueryValidator());
        RuleFor(q => q.Category).IsInEnum();
        RuleFor(q => q.MaxPrice).GreaterThan(0m).AtMostTwoDecimals();
        RuleFor(q => q.SortBy).OneOf(MenuSortFields.All);                               // US-08 AC2
        RuleFor(q => q.SortDirection).SortDirection();
    }
}
