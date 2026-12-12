using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class TransactionTagConfiguration : IEntityTypeConfiguration<TransactionTag>
{
    public void Configure(EntityTypeBuilder<TransactionTag> builder)
    {
        builder.ToTable("transaction_tags");
        builder.HasKey(t => new { t.TenantId, t.TransactionId, t.TagId });
        builder.HasIndex(t => new { t.TenantId, t.TagId });

        builder.HasOne<Transaction>().WithMany().HasForeignKey(t => new { t.TenantId, t.TransactionId }).HasPrincipalKey(t => new { t.TenantId, t.Id });
        builder.HasOne<Tag>().WithMany().HasForeignKey(t => new { t.TenantId, t.TagId }).HasPrincipalKey(t => new { t.TenantId, t.Id });
        builder.HasOne<ClassificationRule>().WithMany().HasForeignKey(t => new { t.TenantId, t.RuleId }).HasPrincipalKey(r => new { r.TenantId, r.Id }).IsRequired(false);
        builder.HasOne<ChangeSet>().WithMany().HasForeignKey(t => new { t.TenantId, t.ChangeSetId }).HasPrincipalKey(c => new { c.TenantId, c.Id }).IsRequired(false);
    }
}
