using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class BankAuthorisationConfiguration : IEntityTypeConfiguration<BankAuthorisation>
{
    public void Configure(EntityTypeBuilder<BankAuthorisation> builder)
    {
        builder.ToTable("bank_authorisations");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.AspspName).HasMaxLength(200);
        builder.Property(a => a.AspspCountry).HasMaxLength(2).IsFixedLength();
        builder.Property(a => a.PsuType).HasMaxLength(20);
        builder.Property(a => a.StateHash).HasMaxLength(32);
        builder.Property(a => a.OutcomeCode).HasMaxLength(50);
        // The state is looked up by its hash, whoever the tenant: the tenant filter then decides whether the row is visible.
        builder.HasIndex(a => a.StateHash).IsUnique();
        builder.HasIndex(a => new { a.TenantId, a.CreatedAt });

        // Single use: two simultaneous callbacks with the same state cannot both consume it.
        builder.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        builder.HasOne<TenantMember>().WithMany().HasForeignKey(a => new { a.TenantId, a.UserId });
        builder.HasOne<EbApplication>().WithMany().HasForeignKey(a => new { a.TenantId, a.EbApplicationId }).HasPrincipalKey(e => new { e.TenantId, e.Id });
        builder.HasOne<BankConnection>().WithMany().HasForeignKey(a => new { a.TenantId, a.BankConnectionId }).HasPrincipalKey(c => new { c.TenantId, c.Id }).IsRequired(false);
    }
}
