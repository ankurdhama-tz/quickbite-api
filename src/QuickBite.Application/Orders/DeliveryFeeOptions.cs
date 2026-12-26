using QuickBite.Domain.Orders;

namespace QuickBite.Application.Orders;

/// <summary>
/// The "DeliveryFee" section of appsettings.json (D7, US-10 AC8). Change the numbers there (or with environment
/// variables such as DeliveryFee__Fee=50) and the next order uses them: no code change, no redeploy.
/// </summary>
public sealed class DeliveryFeeOptions
{
    public const string SectionName = "DeliveryFee";

    // Defaults match the assignment, so a missing section still behaves correctly.
    public decimal Fee { get; set; } = 40.00m;
    public decimal FreeDeliveryThreshold { get; set; } = 500.00m;

    /// <summary>Hands the numbers to the Domain, which knows nothing about configuration.</summary>
    public DeliveryFeePolicy ToPolicy() => new(Fee, FreeDeliveryThreshold);
}
