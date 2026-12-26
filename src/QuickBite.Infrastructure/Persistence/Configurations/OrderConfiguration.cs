using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Domain.Common;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Dishes;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Subtotal).HasPrecision(10, 2);
        builder.Property(o => o.DeliveryFee).HasPrecision(10, 2);
        builder.Property(o => o.Total).HasPrecision(10, 2);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.PlacedAt).IsRequired();
        builder.Property(o => o.LastStatusChangedAt).IsRequired();

        // US-16: both nullable. Orders cancelled before Sprint 2 (and all other orders) have neither.
        builder.Property(o => o.CancellationReason).HasMaxLength(DomainLimits.CancellationReasonMaxLength);
        builder.Property(o => o.CancelledAt);

        // D3: history is permanent. Deleting a customer or restaurant that has orders is refused by the database.
        builder.HasOne<Customer>().WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Restaurant>().WithMany().HasForeignKey(o => o.RestaurantId).OnDelete(DeleteBehavior.Restrict);

        // US-12: "my orders, newest first". This index serves exactly that query
        // (WHERE CustomerId = @id ORDER BY PlacedAt DESC), and also covers the CustomerId foreign key.
        builder.HasIndex(o => new { o.CustomerId, o.PlacedAt });

        // The lines belong to the order (the aggregate). EF reads and writes the private _items field,
        // because the public Items property is a read-only view with no setter.
        builder.HasMany(o => o.Items)
            .WithOne()
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Cascade);   // a line has no meaning without its order
        builder.Navigation(o => o.Items).HasField("_items");
    }
}

internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.DishName).IsRequired().HasMaxLength(DomainLimits.DishNameMaxLength);
        builder.Property(i => i.UnitPrice).HasPrecision(10, 2);
        builder.Property(i => i.LineTotal).HasPrecision(10, 2);
        builder.Property(i => i.Quantity).IsRequired();

        // Kept for traceability (D2). Restrict: a dish that appears in any order can't be deleted.
        builder.HasOne<Dish>().WithMany().HasForeignKey(i => i.DishId).OnDelete(DeleteBehavior.Restrict);
    }
}
