using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class BankAccountConfiguration : IEntityTypeConfiguration<BankAccount>
{
    public void Configure(EntityTypeBuilder<BankAccount> builder)
    {
        builder.ToTable("bank_accounts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.HasAlternateKey(a => new { a.TenantId, a.Id });
        builder.Property(a => a.EbIdentificationHash).HasMaxLength(500);
        builder.Property(a => a.EbAccountUid).HasMaxLength(200);
        builder.Property(a => a.IbanMasked).HasMaxLength(40);
        builder.Property(a => a.CashAccountType).HasMaxLength(20);
        builder.Property(a => a.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(a => a.Name).HasMaxLength(200);
        builder.Property(a => a.Product).HasMaxLength(200);
        builder.Property(a => a.DisplayName).HasMaxLength(200);

        // One row per real account, whoever connected it: a second family member connecting the same account must reuse the row.
        builder.HasIndex(a => new { a.TenantId, a.EbIdentificationHash }).IsUnique();
        builder.HasIndex(a => new { a.TenantId, a.IbanHash }).IsUnique().HasFilter("iban_hash IS NOT NULL");

        builder.Property(a => a.SettlementText).HasMaxLength(100);

        builder.HasOne<BankConnection>().WithMany().HasForeignKey(a => new { a.TenantId, a.BankConnectionId }).HasPrincipalKey(c => new { c.TenantId, c.Id }).IsRequired(false);
        builder.HasOne<BankAccount>().WithMany().HasForeignKey(a => new { a.TenantId, a.SettlementAccountId }).HasPrincipalKey(a => new { a.TenantId, a.Id }).IsRequired(false);
    }
}
