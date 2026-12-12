using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Infrastructure.Persistence.Converters;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("tags");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.HasAlternateKey(t => new { t.TenantId, t.Id });
        builder.Property(t => t.Name).HasMaxLength(200);
        builder.Property(t => t.Color).HasMaxLength(20);
        builder.Property(t => t.Path).HasColumnType("ltree").HasConversion<LTreeConverter>();
        builder.HasIndex(t => t.Path).HasMethod("gist");
        builder.HasIndex(t => new { t.TenantId, t.ParentId, t.Name }).IsUnique().AreNullsDistinct(false);

        builder.HasOne<Tag>().WithMany().HasForeignKey(t => new { t.TenantId, t.ParentId }).HasPrincipalKey(t => new { t.TenantId, t.Id }).IsRequired(false);
    }
}
