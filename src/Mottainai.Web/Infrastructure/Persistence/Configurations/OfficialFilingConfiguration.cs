using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class OfficialFilingConfiguration : IEntityTypeConfiguration<OfficialFiling>
{
    public void Configure(EntityTypeBuilder<OfficialFiling> builder)
    {
        builder.ToTable("official_filings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Accession).HasMaxLength(25);
        builder.Property(x => x.Form).HasMaxLength(10);
        builder.Property(x => x.DocumentUrl).HasMaxLength(500);
        builder.Property(x => x.Language).HasMaxLength(5);
        builder.HasOne<OfficialCompany>().WithMany().HasForeignKey(x => x.CompanyId);
        builder.HasIndex(x => new { x.CompanyId, x.Accession }).IsUnique().HasDatabaseName("ux_official_filings_accession");
        builder.HasIndex(x => new { x.CompanyId, x.FiledOn });
    }
}
