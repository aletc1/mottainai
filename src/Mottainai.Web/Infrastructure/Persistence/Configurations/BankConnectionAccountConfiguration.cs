using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class BankConnectionAccountConfiguration : IEntityTypeConfiguration<BankConnectionAccount>
{
    public void Configure(EntityTypeBuilder<BankConnectionAccount> builder)
    {
        builder.ToTable("bank_connection_accounts");
        builder.HasKey(l => new { l.TenantId, l.BankConnectionId, l.BankAccountId });
        builder.Property(l => l.BankConnectionId).ValueGeneratedNever();
        builder.Property(l => l.BankAccountId).ValueGeneratedNever();
        builder.Property(l => l.EbAccountUid).HasMaxLength(200);
        builder.HasIndex(l => new { l.TenantId, l.BankAccountId });

        builder.HasOne<BankConnection>().WithMany().HasForeignKey(l => new { l.TenantId, l.BankConnectionId }).HasPrincipalKey(c => new { c.TenantId, c.Id });
        builder.HasOne<BankAccount>().WithMany().HasForeignKey(l => new { l.TenantId, l.BankAccountId }).HasPrincipalKey(a => new { a.TenantId, a.Id });
    }
}
