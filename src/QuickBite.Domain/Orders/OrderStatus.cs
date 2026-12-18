namespace QuickBite.Domain.Orders;

public enum OrderStatus
{
    Placed = 1,
    Preparing = 2,
    OutForDelivery = 3,
    Delivered = 4,
    Cancelled = 5
}
