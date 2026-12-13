using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class DashboardCardRowConfiguration : IEntityTypeConfiguration<DashboardCardRow>
{
    public const int LabelMaxLength = 40;

    public void Configure(EntityTypeBuilder<DashboardCardRow> builder)
    {
        builder.ToTable("dashboard_card_rows", table => table.HasCheckConstraint("ck_dashboard_card_rows_a_node", "category_id IS NOT NULL OR tag_id IS NOT NULL"));
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Label).HasMaxLength(LabelMaxLength);
        builder.HasIndex(r => new { r.TenantId, r.CardId, r.Position });
        builder.HasIndex(r => new { r.TenantId, r.CategoryId });
        builder.HasIndex(r => new { r.TenantId, r.TagId });

        // Every reference to another tenant table carries the tenant, so a row can never point at another family's card, category or tag.
        builder.HasOne<DashboardCard>().WithMany().HasForeignKey(r => new { r.TenantId, r.CardId }).HasPrincipalKey(c => new { c.TenantId, c.Id });
        builder.HasOne<Category>().WithMany().HasForeignKey(r => new { r.TenantId, r.CategoryId }).HasPrincipalKey(c => new { c.TenantId, c.Id }).IsRequired(false);
        builder.HasOne<Tag>().WithMany().HasForeignKey(r => new { r.TenantId, r.TagId }).HasPrincipalKey(t => new { t.TenantId, t.Id }).IsRequired(false);
    }
}
