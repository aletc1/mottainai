using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketInstrumentConfiguration : IEntityTypeConfiguration<MarketInstrument>
{
    public void Configure(EntityTypeBuilder<MarketInstrument> builder)
    {
        builder.ToTable("market_instruments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Key).HasMaxLength(40);
        builder.Property(x => x.Isin).HasMaxLength(12);
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.DisplayTicker).HasMaxLength(30);
        builder.Property(x => x.Subtitle).HasMaxLength(100);
        builder.Property(x => x.Country).HasMaxLength(2);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.Venue).HasMaxLength(10);
        builder.Property(x => x.HomeMic).HasMaxLength(4);
        builder.Property(x => x.SecurityType).HasMaxLength(40);
        builder.Property(x => x.IssuerLei).HasMaxLength(20).IsFixedLength();
        builder.Property(x => x.LogoUrl).HasMaxLength(500);
        builder.Property(x => x.Derivatives).HasColumnType("text[]");
        builder.Property(x => x.SearchText).HasMaxLength(300);
        builder.HasIndex(i => i.Key).IsUnique();
        builder.HasIndex(i => i.Isin).IsUnique().HasFilter("isin IS NOT NULL");
        builder.HasIndex(i => new { i.IsActive, i.AssetClass, i.PopularityRank });
        builder.HasIndex(i => new { i.Region, i.AssetClass, i.IsActive });
        builder.HasIndex(i => i.IssuerLei).HasFilter("issuer_lei IS NOT NULL");
        builder.HasOne<OfficialCompany>().WithMany().HasForeignKey(i => i.OfficialCompanyId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(i => i.OfficialCompanyId).HasFilter("official_company_id IS NOT NULL");
    }
}
