using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class SyncRunConfiguration : IEntityTypeConfiguration<SyncRun>
{
    public void Configure(EntityTypeBuilder<SyncRun> builder)
    {
        builder.ToTable("sync_runs");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.ErrorCode).HasMaxLength(100);
        builder.HasIndex(r => new { r.TenantId, r.BankConnectionId, r.StartedAt });

        builder.HasOne<BankConnection>().WithMany().HasForeignKey(r => new { r.TenantId, r.BankConnectionId }).HasPrincipalKey(c => new { c.TenantId, c.Id });
    }
}
