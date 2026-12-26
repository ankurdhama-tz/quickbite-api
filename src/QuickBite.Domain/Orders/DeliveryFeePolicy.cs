namespace QuickBite.Domain.Orders;

/// <summary>
/// The delivery fee rule (US-10 AC8). The numbers come from configuration, but the Domain does not read
/// configuration itself: the Application layer reads appsettings and hands the values over as this record.
/// </summary>
public sealed record DeliveryFeePolicy
{
    public decimal Fee { get; }
    public decimal FreeDeliveryThreshold { get; }

    public DeliveryFeePolicy(decimal fee, decimal freeDeliveryThreshold)
    {
        if (fee < 0)
            throw new ArgumentOutOfRangeException(nameof(fee), fee, "Delivery fee cannot be negative.");
        if (freeDeliveryThreshold < 0)
            throw new ArgumentOutOfRangeException(nameof(freeDeliveryThreshold), freeDeliveryThreshold,
                "Free delivery threshold cannot be negative.");

        Fee = fee;
        FreeDeliveryThreshold = freeDeliveryThreshold;
    }

    // "Free from ₹500 upwards": exactly 500.00 is free, 499.99 pays the fee.
    // 0.00m, not 0m: a decimal remembers its scale, so this serializes as 0.00 like every other amount.
    public decimal FeeFor(decimal subtotal) => subtotal >= FreeDeliveryThreshold ? 0.00m : Fee;
}
