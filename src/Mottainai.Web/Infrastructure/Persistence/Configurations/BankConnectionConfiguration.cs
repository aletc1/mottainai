using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class BankConnectionConfiguration : IEntityTypeConfiguration<BankConnection>
{
    public void Configure(EntityTypeBuilder<BankConnection> builder)
    {
        builder.ToTable("bank_connections");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasAlternateKey(c => new { c.TenantId, c.Id });
        builder.Property(c => c.AspspName).HasMaxLength(200);
        builder.Property(c => c.AspspCountry).HasMaxLength(2).IsFixedLength();
        builder.Property(c => c.PsuType).HasMaxLength(20);
        builder.Property(c => c.EbSessionId).HasMaxLength(200);
        builder.Property(c => c.LastErrorCode).HasMaxLength(100);

        builder.HasOne<EbApplication>().WithMany().HasForeignKey(c => new { c.TenantId, c.EbApplicationId }).HasPrincipalKey(a => new { a.TenantId, a.Id });
        builder.HasOne<TenantMember>().WithMany().HasForeignKey(c => new { c.TenantId, c.OwnerUserId });
    }
}
