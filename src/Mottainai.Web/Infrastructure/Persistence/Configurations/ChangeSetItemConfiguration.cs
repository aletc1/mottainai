using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class ChangeSetItemConfiguration : IEntityTypeConfiguration<ChangeSetItem>
{
    public void Configure(EntityTypeBuilder<ChangeSetItem> builder)
    {
        builder.ToTable("change_set_items");
        builder.HasKey(i => new { i.TenantId, i.ChangeSetId, i.TransactionId });
        builder.Property(i => i.Before).HasColumnType("jsonb");
        builder.Property(i => i.After).HasColumnType("jsonb");

        // "Which change sets touched this transaction".
        builder.HasIndex(i => new { i.TenantId, i.TransactionId });

        builder.HasOne<ChangeSet>().WithMany().HasForeignKey(i => new { i.TenantId, i.ChangeSetId }).HasPrincipalKey(c => new { c.TenantId, c.Id });
        builder.HasOne<Transaction>().WithMany().HasForeignKey(i => new { i.TenantId, i.TransactionId }).HasPrincipalKey(t => new { t.TenantId, t.Id });
    }
}
