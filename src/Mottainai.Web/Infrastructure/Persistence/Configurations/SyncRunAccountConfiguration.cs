using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class SyncRunAccountConfiguration : IEntityTypeConfiguration<SyncRunAccount>
{
    public void Configure(EntityTypeBuilder<SyncRunAccount> builder)
    {
        builder.ToTable("sync_run_accounts");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Strategy).HasMaxLength(20);
        builder.Property(r => r.ErrorCode).HasMaxLength(100);
        builder.HasIndex(r => new { r.TenantId, r.SyncRunId });
        builder.HasIndex(r => new { r.TenantId, r.BankAccountId, r.StartedAt });

        builder.HasOne<SyncRun>().WithMany().HasForeignKey(r => new { r.TenantId, r.SyncRunId }).HasPrincipalKey(s => new { s.TenantId, s.Id });
        builder.HasOne<BankAccount>().WithMany().HasForeignKey(r => new { r.TenantId, r.BankAccountId }).HasPrincipalKey(a => new { a.TenantId, a.Id });
    }
}
