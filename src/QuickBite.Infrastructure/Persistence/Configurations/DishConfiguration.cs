using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Domain.Common;
using QuickBite.Domain.Dishes;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Infrastructure.Persistence.Configurations;

internal sealed class DishConfiguration : IEntityTypeConfiguration<Dish>
{
    public void Configure(EntityTypeBuilder<Dish> builder)
    {
        builder.ToTable("Dishes");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Name).IsRequired().HasMaxLength(DomainLimits.DishNameMaxLength);
        builder.Property(d => d.Description).HasMaxLength(DomainLimits.DishDescriptionMaxLength);   // nullable
        builder.Property(d => d.Price).HasPrecision(10, 2);                                            // D1: numeric(10,2)
        builder.Property(d => d.IsAvailable).IsRequired();
        builder.Property(d => d.IsVegetarian).IsRequired();                                           // US-15

        // Stored as text ("MainCourse"), not a number: readable in the database, and reordering the enum
        // can't silently change what existing rows mean.
        builder.Property(d => d.Category).HasConversion<string>().HasMaxLength(20);

        // A dish belongs to exactly one restaurant. Restrict (D3): the database refuses to delete a
        // restaurant that still has dishes, instead of silently deleting them.
        builder.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(d => d.RestaurantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
