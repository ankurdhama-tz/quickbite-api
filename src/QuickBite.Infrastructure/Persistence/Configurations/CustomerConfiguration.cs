using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Domain.Common;
using QuickBite.Domain.Customers;

namespace QuickBite.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.FullName).IsRequired().HasMaxLength(DomainLimits.CustomerNameMaxLength);
        builder.Property(c => c.Email).IsRequired().HasMaxLength(DomainLimits.CustomerEmailMaxLength);
        builder.Property(c => c.Phone).IsRequired().HasMaxLength(DomainLimits.CustomerPhoneLength);
        builder.Property(c => c.JoinedAt).IsRequired();

        // D6: the entity always stores the email in lower case, so a plain unique index is enough to make
        // "a@x.com" and "A@X.com" collide. This is the real guarantee; a code-only check has a race condition.
        builder.HasIndex(c => c.Email).IsUnique();
    }
}
