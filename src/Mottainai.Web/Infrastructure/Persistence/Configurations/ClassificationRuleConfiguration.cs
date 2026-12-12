using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class ClassificationRuleConfiguration : IEntityTypeConfiguration<ClassificationRule>
{
    public void Configure(EntityTypeBuilder<ClassificationRule> builder)
    {
        builder.ToTable("classification_rules");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasAlternateKey(r => new { r.TenantId, r.Id });
        builder.Property(r => r.Name).HasMaxLength(200).HasDefaultValue("");
        builder.Property(r => r.SeedKey).HasMaxLength(100);
        builder.Property(r => r.Version).HasDefaultValue(1);
        builder.Property(r => r.Conditions).HasColumnType("jsonb");
        builder.Property(r => r.Actions).HasColumnType("jsonb");
        builder.HasIndex(r => new { r.TenantId, r.Priority });
        builder.HasIndex(r => new { r.TenantId, r.SeedKey }).IsUnique().HasFilter("seed_key IS NOT NULL");
    }
}
