using QuickBite.Domain.Common;
using QuickBite.Domain.Dishes;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Domain.Orders;

/// <summary>
/// The order aggregate root. Its lines (<see cref="OrderItem"/>) are created and owned only by it.
/// It guards its own pricing (US-10) and its status state machine (US-13, US-14, D4).
/// </summary>
public class Order : Entity
{
    // The real list is private; outsiders get a read-only view, so nobody can add or remove lines.
    private readonly List<OrderItem> _items = [];

    public Guid CustomerId { get; private set; }
    public Guid RestaurantId { get; private set; }
    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();

    public decimal Subtotal { get; private set; }
    public decimal DeliveryFee { get; private set; }
    public decimal Total { get; private set; }

    public OrderStatus Status { get; private set; }
    public DateTimeOffset PlacedAt { get; private set; }
    public DateTimeOffset LastStatusChangedAt { get; private set; }

    // US-16 (Sprint 2). Null for every order that was never cancelled, and for orders cancelled before the
    // upgrade (AC4): we never invent a reason or a time we don't know.
    public string? CancellationReason { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }

    private Order()
    {
    }

    /// <summary>
    /// Places an order. <paramref name="dishes"/> are the dishes the caller loaded for the requested ids
    /// (in one query, D8); an id with no loaded dish is reported as a problem dish.
    /// </summary>
    public static Order Place(
        Guid customerId,
        Restaurant restaurant,
        IReadOnlyCollection<OrderLine> lines,
        IReadOnlyCollection<Dish> dishes,
        DeliveryFeePolicy feePolicy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(restaurant);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(dishes);
        ArgumentNullException.ThrowIfNull(feePolicy);

        if (customerId == Guid.Empty)
            throw new ArgumentException("A customer is required.", nameof(customerId));

        // Shape of the request (AC2, AC3). The validator returns these as 400 first; reaching here is a bug.
        GuardLineShape(lines);

        // Business rules that need the loaded data (AC5, AC6) -> 422.
        if (!restaurant.IsOpen)
            throw new BusinessRuleException($"Restaurant '{restaurant.Name}' is closed and is not accepting orders.");

        var dishesById = dishes.ToDictionary(d => d.Id);
        var problems = new List<string>();

        foreach (var line in lines)
        {
            if (!dishesById.TryGetValue(line.DishId, out var dish))
                problems.Add($"Dish {line.DishId} does not exist.");
            else if (dish.RestaurantId != restaurant.Id)
                problems.Add($"'{dish.Name}' ({dish.Id}) belongs to a different restaurant.");
            else if (!dish.IsAvailable)
                problems.Add($"'{dish.Name}' ({dish.Id}) is currently unavailable.");
        }

        // Collect every problem first, then report them together: the customer fixes the cart once.
        if (problems.Count > 0)
            throw new BusinessRuleException("Some dishes cannot be ordered.", problems);

        var order = new Order
        {
            Id = Guid.CreateVersion7(),
            CustomerId = customerId,
            RestaurantId = restaurant.Id,
            Status = OrderStatus.Placed,       // AC10
            PlacedAt = now,
            LastStatusChangedAt = now
        };

        foreach (var line in lines)
        {
            var dish = dishesById[line.DishId];
            // Snapshot (AC7): copy today's name and price into the line.
            order._items.Add(OrderItem.Create(order.Id, dish.Id, dish.Name, dish.Price, line.Quantity));
        }

        order.Subtotal = order._items.Sum(i => i.LineTotal);       // AC9
        order.DeliveryFee = feePolicy.FeeFor(order.Subtotal);      // AC8
        order.Total = order.Subtotal + order.DeliveryFee;          // AC9
        return order;
    }

    /// <summary>
    /// Restaurant manager moves the order one step forward (US-13). Skipping, going backwards,
    /// or changing a final order is a 409 conflict with the current status.
    /// </summary>
    public void MoveTo(OrderStatus target, DateTimeOffset now)
    {
        if (!Enum.IsDefined(target))
            throw new ArgumentException("Unknown order status.", nameof(target));

        EnsureNotFinal();

        if (target == OrderStatus.Cancelled)
            throw new ConflictException("Only the customer can cancel an order, and only while it is Placed.");

        var next = NextStatus(Status);
        if (target != next)
            throw new ConflictException($"Cannot move the order from {Status} to {target}. The next allowed status is {next}.");

        Status = target;
        LastStatusChangedAt = now;     // AC4
    }

    /// <summary>
    /// Customer cancels (US-14), giving a reason (US-16). Allowed only while the order is Placed.
    /// The validator already turned a missing or too-long reason into a 400; the Guard here is the last line of defence.
    /// </summary>
    public void Cancel(string reason, DateTimeOffset now)
    {
        var cleanReason = Guard.RequiredText(reason, DomainLimits.CancellationReasonMaxLength, nameof(reason));

        if (Status != OrderStatus.Placed)
            throw new ConflictException(
                $"The order is {Status} and can no longer be cancelled. Orders can only be cancelled while they are Placed.");

        Status = OrderStatus.Cancelled;
        CancellationReason = cleanReason;      // US-16 AC1
        CancelledAt = now;                     // AC2
        LastStatusChangedAt = now;
    }

    private void EnsureNotFinal()
    {
        if (Status is OrderStatus.Delivered or OrderStatus.Cancelled)
            throw new ConflictException($"The order is {Status}, which is final. Its status can no longer change.");
    }

    // The forward path of the state machine, in one place. Final states have no next step.
    private static OrderStatus NextStatus(OrderStatus current) => current switch
    {
        OrderStatus.Placed => OrderStatus.Preparing,
        OrderStatus.Preparing => OrderStatus.OutForDelivery,
        OrderStatus.OutForDelivery => OrderStatus.Delivered,
        _ => throw new InvalidOperationException($"{current} has no next status.")
    };

    private static void GuardLineShape(IReadOnlyCollection<OrderLine> lines)
    {
        if (lines.Count is < 1 or > DomainLimits.MaxDishesPerOrder)
            throw new ArgumentException(
                $"An order must have between 1 and {DomainLimits.MaxDishesPerOrder} dishes.", nameof(lines));

        if (lines.Any(l => l.Quantity is < DomainLimits.MinQuantity or > DomainLimits.MaxQuantity))
            throw new ArgumentException(
                $"Each quantity must be between {DomainLimits.MinQuantity} and {DomainLimits.MaxQuantity}.", nameof(lines));

        if (lines.Select(l => l.DishId).Distinct().Count() != lines.Count)
            throw new ArgumentException("The same dish cannot appear twice in one order.", nameof(lines));
    }
}
