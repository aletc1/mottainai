using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class ClassificationRuleVersionConfiguration : IEntityTypeConfiguration<ClassificationRuleVersion>
{
    public void Configure(EntityTypeBuilder<ClassificationRuleVersion> builder)
    {
        builder.ToTable("classification_rule_versions");
        builder.HasKey(v => new { v.TenantId, v.RuleId, v.Version });
        builder.Property(v => v.Name).HasMaxLength(200);
        builder.Property(v => v.Conditions).HasColumnType("jsonb");
        builder.Property(v => v.Actions).HasColumnType("jsonb");

        builder.HasOne<ClassificationRule>().WithMany().HasForeignKey(v => new { v.TenantId, v.RuleId }).HasPrincipalKey(r => new { r.TenantId, r.Id });
    }
}
