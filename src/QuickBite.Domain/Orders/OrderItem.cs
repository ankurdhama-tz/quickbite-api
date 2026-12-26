using QuickBite.Domain.Common;

namespace QuickBite.Domain.Orders;

/// <summary>
/// One line of a placed order. A snapshot (D2): name and price are copied at order time and never
/// change, even if the dish is renamed or repriced later (US-06 AC2, US-10 AC7).
/// </summary>
public class OrderItem : Entity
{
    public Guid OrderId { get; private set; }
    public Guid DishId { get; private set; }           // kept for traceability, not for reading the price
    public string DishName { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public decimal LineTotal { get; private set; }

    private OrderItem()
    {
    }

    // internal: only Order (same project) may create lines, so a line can never exist outside an order.
    internal static OrderItem Create(Guid orderId, Guid dishId, string dishName, decimal unitPrice, int quantity)
    {
        return new OrderItem
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            DishId = dishId,
            DishName = dishName,
            UnitPrice = unitPrice,
            Quantity = quantity,
            LineTotal = unitPrice * quantity    // exact: decimal, and the price has at most 2 decimal places
        };
    }
}
