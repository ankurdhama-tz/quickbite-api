namespace QuickBite.Domain.Orders;

/// <summary>What the customer asked for: which dish and how many. Input to <see cref="Order.Place"/>.</summary>
public sealed record OrderLine(Guid DishId, int Quantity);
