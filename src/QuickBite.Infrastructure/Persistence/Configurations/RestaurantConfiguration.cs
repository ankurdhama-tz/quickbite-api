using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Domain.Common;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Infrastructure.Persistence.Configurations;

internal sealed class RestaurantConfiguration : IEntityTypeConfiguration<Restaurant>
{
    public void Configure(EntityTypeBuilder<Restaurant> builder)
    {
        builder.ToTable("Restaurants");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Name).IsRequired().HasMaxLength(DomainLimits.RestaurantNameMaxLength);
        builder.Property(r => r.City).IsRequired().HasMaxLength(DomainLimits.CityMaxLength);
        builder.Property(r => r.IsOpen).IsRequired();
        builder.Property(r => r.JoinedAt).IsRequired();

        // US-02 filters restaurants by city.
        builder.HasIndex(r => r.City);
    }
}
