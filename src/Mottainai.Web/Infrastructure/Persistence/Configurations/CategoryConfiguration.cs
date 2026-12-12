using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Infrastructure.Persistence.Converters;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasAlternateKey(c => new { c.TenantId, c.Id });
        builder.Property(c => c.Key).HasMaxLength(100);
        builder.Property(c => c.Name).HasMaxLength(200);
        builder.Property(c => c.Icon).HasMaxLength(100);
        builder.Property(c => c.Color).HasMaxLength(20);
        builder.Property(c => c.Path).HasColumnType("ltree").HasConversion<LTreeConverter>();
        builder.HasIndex(c => new { c.TenantId, c.Key }).IsUnique();

        // Subtree queries done in SQL (reports, S10) and the path rewrite of a move.
        builder.HasIndex(c => c.Path).HasMethod("gist");

        // Names are unique among siblings; NULLS NOT DISTINCT makes two roots with the same name a duplicate too.
        builder.HasIndex(c => new { c.TenantId, c.ParentId, c.Name }).IsUnique().AreNullsDistinct(false);

        builder.HasOne<Category>().WithMany().HasForeignKey(c => new { c.TenantId, c.ParentId }).HasPrincipalKey(c => new { c.TenantId, c.Id }).IsRequired(false);
    }
}
