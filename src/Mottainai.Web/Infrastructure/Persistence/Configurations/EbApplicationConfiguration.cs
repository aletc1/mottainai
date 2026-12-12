using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class EbApplicationConfiguration : IEntityTypeConfiguration<EbApplication>
{
    public void Configure(EntityTypeBuilder<EbApplication> builder)
    {
        builder.ToTable("eb_applications");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.HasAlternateKey(a => new { a.TenantId, a.Id });
        builder.Property(a => a.EbAppId).HasMaxLength(100);
        builder.Property(a => a.DisplayName).HasMaxLength(200);
        builder.Property(a => a.KeyVaultKeyName).HasMaxLength(200);
        builder.HasIndex(a => new { a.TenantId, a.EbAppId }).IsUnique();

        builder.HasOne<TenantMember>().WithMany().HasForeignKey(a => new { a.TenantId, a.OwnerUserId });
    }
}
