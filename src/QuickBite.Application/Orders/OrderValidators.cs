using FluentValidation;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Common.Validation;
using QuickBite.Domain.Common;

namespace QuickBite.Application.Orders;

/// <summary>
/// Everything about an order that can be judged from the request alone (D5 → 400). Whether the restaurant is open
/// or the dishes are available needs the database, so Order.Place decides that (→ 422).
/// </summary>
/// <summary>US-16 AC1: a reason is required, at most 250 characters (counted after trimming).</summary>
internal sealed class CancelOrderRequestValidator : AbstractValidator<CancelOrderRequest>
{
    public CancelOrderRequestValidator()
    {
        RuleFor(c => c.Reason).RequiredText(DomainLimits.CancellationReasonMaxLength);
    }
}

internal sealed class PlaceOrderRequestValidator : AbstractValidator<PlaceOrderRequest>
{
    public PlaceOrderRequestValidator()
    {
        RuleFor(o => o.CustomerId).NotNull().NotEqual(Guid.Empty);
        RuleFor(o => o.RestaurantId).NotNull().NotEqual(Guid.Empty);

        RuleFor(o => o.Items)
            .NotNull().WithMessage("'Items' is required.")
            .Must(items => items is not null && items.Count is >= 1 and <= DomainLimits.MaxDishesPerOrder)
            .WithMessage($"An order must have between 1 and {DomainLimits.MaxDishesPerOrder} dishes.")   // US-10 AC2
            .Must(HaveNoRepeatedDish)
            .WithMessage("The same dish cannot appear twice in one order; increase its quantity instead.");   // AC3

        // RuleForEach checks every line and names it in the error: "items[2].quantity".
        RuleForEach(o => o.Items).ChildRules(line =>
        {
            line.RuleFor(l => l.DishId).NotNull().NotEqual(Guid.Empty);
            line.RuleFor(l => l.Quantity)
                .NotNull()
                .InclusiveBetween(DomainLimits.MinQuantity, DomainLimits.MaxQuantity);                       // AC2
        });
    }

    private static bool HaveNoRepeatedDish(IReadOnlyList<OrderLineRequest>? items) =>
        items is null || items.Where(i => i.DishId is not null).GroupBy(i => i.DishId).All(g => g.Count() == 1);
}

internal sealed class ChangeOrderStatusRequestValidator : AbstractValidator<ChangeOrderStatusRequest>
{
    public ChangeOrderStatusRequestValidator()
    {
        RuleFor(r => r.Status).NotNull().IsInEnum();
    }
}

internal sealed class OrderHistoryQueryValidator : AbstractValidator<OrderHistoryQuery>
{
    public OrderHistoryQueryValidator()
    {
        Include(new PagedQueryValidator());
        RuleFor(q => q.Status).IsInEnum();
    }
}
