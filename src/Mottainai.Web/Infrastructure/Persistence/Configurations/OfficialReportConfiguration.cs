using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class OfficialReportConfiguration : IEntityTypeConfiguration<OfficialReport>
{
    public void Configure(EntityTypeBuilder<OfficialReport> builder)
    {
        builder.ToTable("official_reports");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.ReportId).HasMaxLength(20);
        builder.Property(x => x.JsonUrl).HasMaxLength(300);
        builder.Property(x => x.ReportUrl).HasMaxLength(300);
        builder.Property(x => x.LastErrorCode).HasMaxLength(40);
        builder.HasOne<OfficialCompany>().WithMany().HasForeignKey(x => x.CompanyId);
        builder.HasIndex(x => x.ReportId).IsUnique().HasDatabaseName("ux_official_reports_report_id");
        builder.HasIndex(x => new { x.CompanyId, x.PeriodEnd });
        builder.HasIndex(x => x.ReadAt);
    }
}
