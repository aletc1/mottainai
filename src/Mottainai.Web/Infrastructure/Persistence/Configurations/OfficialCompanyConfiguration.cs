using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class OfficialCompanyConfiguration : IEntityTypeConfiguration<OfficialCompany>
{
    public void Configure(EntityTypeBuilder<OfficialCompany> builder)
    {
        builder.ToTable("official_companies");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Source).HasMaxLength(20);
        builder.Property(x => x.Identifier).HasMaxLength(20);
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.Country).HasMaxLength(2);
        builder.Property(x => x.Sic).HasMaxLength(4);
        builder.Property(x => x.EntityType).HasMaxLength(20);
        builder.Property(x => x.Tickers).HasColumnType("text[]");
        builder.Property(x => x.Exchange).HasMaxLength(20);
        builder.Property(x => x.LastAnnualForm).HasMaxLength(10);
        builder.Property(x => x.SizeBasis).HasMaxLength(20);
        builder.Property(x => x.SizeCurrency).HasMaxLength(3);
        builder.Property(x => x.SizeValue).HasPrecision(18, 2);
        builder.Property(x => x.SizeEur).HasPrecision(18, 2);
        builder.Property(x => x.LastErrorCode).HasMaxLength(40);
        builder.HasIndex(x => new { x.Source, x.Identifier }).IsUnique().HasDatabaseName("ux_official_companies_identifier");
        builder.HasIndex(x => new { x.Source, x.InUniverse });
    }
}
