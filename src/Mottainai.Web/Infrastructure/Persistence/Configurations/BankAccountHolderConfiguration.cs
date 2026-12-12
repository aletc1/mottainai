using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class BankAccountHolderConfiguration : IEntityTypeConfiguration<BankAccountHolder>
{
    public void Configure(EntityTypeBuilder<BankAccountHolder> builder)
    {
        builder.ToTable("bank_account_holders", table => table.HasCheckConstraint("ck_bank_account_holders_share", "share > 0 AND share <= 1"));
        builder.HasKey(h => new { h.TenantId, h.BankAccountId, h.UserId });
        builder.Property(h => h.BankAccountId).ValueGeneratedNever();
        builder.Property(h => h.UserId).ValueGeneratedNever();
        builder.Property(h => h.Share).HasPrecision(5, 4);
        builder.HasIndex(h => new { h.TenantId, h.UserId });

        builder.HasOne<BankAccount>().WithMany().HasForeignKey(h => new { h.TenantId, h.BankAccountId }).HasPrincipalKey(a => new { a.TenantId, a.Id });
        builder.HasOne<TenantMember>().WithMany().HasForeignKey(h => new { h.TenantId, h.UserId });
    }
}
