using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class BalanceConfiguration : IEntityTypeConfiguration<Balance>
{
    public void Configure(EntityTypeBuilder<Balance> builder)
    {
        builder.ToTable("balances");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.BalanceType).HasMaxLength(20);
        builder.ConfigureMoney(b => b.Amount);
        builder.HasIndex(b => new { b.TenantId, b.BankAccountId, b.FetchedAt });

        builder.HasOne<BankAccount>().WithMany().HasForeignKey(b => new { b.TenantId, b.BankAccountId }).HasPrincipalKey(a => new { a.TenantId, a.Id });
    }
}
