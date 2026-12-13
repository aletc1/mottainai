using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class DashboardCardConfiguration : IEntityTypeConfiguration<DashboardCard>
{
    public const int TitleMaxLength = 60;

    public void Configure(EntityTypeBuilder<DashboardCard> builder)
    {
        builder.ToTable("dashboard_cards");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasAlternateKey(c => new { c.TenantId, c.Id });
        builder.Property(c => c.Title).HasMaxLength(TitleMaxLength);
        builder.Property(c => c.ShowAllTime).HasDefaultValue(true);
        builder.HasIndex(c => new { c.TenantId, c.Position });
    }
}
