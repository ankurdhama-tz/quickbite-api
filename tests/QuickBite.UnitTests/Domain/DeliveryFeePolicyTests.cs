using QuickBite.Domain.Orders;

namespace QuickBite.UnitTests.Domain;

public class DeliveryFeePolicyTests
{
    // The three examples from the assignment's "Delivery fee examples" table, plus the boundary itself.
    // decimal can't be written in [InlineData] (attributes only accept compile-time constants of
    // simple types), so the data comes from a TheoryData property instead.
    public static TheoryData<decimal, decimal> FeeExamples => new()
    {
        { 320.00m, 40.00m },
        { 499.99m, 40.00m },   // one paisa below the threshold still pays
        { 500.00m, 0.00m },    // "free from ₹500 upwards": exactly 500 is free
        { 1200.00m, 0.00m }
    };

    [Theory]
    [MemberData(nameof(FeeExamples))]
    public void FeeFor_matches_the_assignment_examples(decimal subtotal, decimal expectedFee)
    {
        var fee = TestData.DefaultFees.FeeFor(subtotal);

        Assert.Equal(expectedFee, fee);
    }

    [Fact]
    public void Different_configured_values_are_used()
    {
        var policy = new DeliveryFeePolicy(fee: 25m, freeDeliveryThreshold: 300m);

        Assert.Equal(25m, policy.FeeFor(299.99m));
        Assert.Equal(0m, policy.FeeFor(300m));
    }

    [Theory]
    [InlineData(-1, 500)]
    [InlineData(40, -1)]
    public void Negative_values_are_refused(int fee, int threshold)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeliveryFeePolicy(fee, threshold));
    }
}
