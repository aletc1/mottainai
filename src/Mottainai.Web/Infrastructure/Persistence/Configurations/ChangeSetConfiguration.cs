using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class ChangeSetConfiguration : IEntityTypeConfiguration<ChangeSet>
{
    public void Configure(EntityTypeBuilder<ChangeSet> builder)
    {
        builder.ToTable("change_sets");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasAlternateKey(c => new { c.TenantId, c.Id });
        builder.Property(c => c.Summary).HasColumnType("jsonb");
        builder.Property(c => c.Skipped).HasColumnType("jsonb");
        builder.HasIndex(c => new { c.TenantId, c.CreatedAt });

        // Two applies of the same draft race: the loser's update fails on the row version and it re-reads the set (docs/decisions/0013-change-sets.md).
        builder.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        builder.HasOne<ClassificationRule>().WithMany().HasForeignKey(c => new { c.TenantId, c.RuleId }).HasPrincipalKey(r => new { r.TenantId, r.Id }).IsRequired(false);
        builder.HasOne<SyncRun>().WithMany().HasForeignKey(c => new { c.TenantId, c.SyncRunId }).HasPrincipalKey(r => new { r.TenantId, r.Id }).IsRequired(false);
    }
}
