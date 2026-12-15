using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketFundamentalYearConfiguration : IEntityTypeConfiguration<MarketFundamentalYear>
{
    public void Configure(EntityTypeBuilder<MarketFundamentalYear> builder)
    {
        builder.ToTable("market_fundamental_years");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.Source).HasMaxLength(20);

        // Money is numeric(18,2) (invariant 5); the per-share figure is like a price; share counts have no use for decimals but a source may state them.
        foreach (var property in new[]
        {
            nameof(MarketFundamentalYear.Revenue), nameof(MarketFundamentalYear.GrossProfit), nameof(MarketFundamentalYear.OperatingIncome), nameof(MarketFundamentalYear.Ebitda),
            nameof(MarketFundamentalYear.DepreciationAmortization), nameof(MarketFundamentalYear.NetIncome), nameof(MarketFundamentalYear.OperatingCashFlow), nameof(MarketFundamentalYear.Capex),
            nameof(MarketFundamentalYear.FreeCashFlow), nameof(MarketFundamentalYear.TotalDebt), nameof(MarketFundamentalYear.LeaseObligations), nameof(MarketFundamentalYear.Cash),
            nameof(MarketFundamentalYear.NetDebt), nameof(MarketFundamentalYear.DilutedShares), nameof(MarketFundamentalYear.SharesOutstanding), nameof(MarketFundamentalYear.DividendsPaid),
            nameof(MarketFundamentalYear.TotalAssets), nameof(MarketFundamentalYear.Equity), nameof(MarketFundamentalYear.InterestExpense),
            nameof(MarketFundamentalYear.PretaxIncome), nameof(MarketFundamentalYear.IncomeTaxExpense),
        })
        {
            builder.Property(property).HasPrecision(18, 2);
        }

        builder.Property(x => x.EpsDiluted).HasPrecision(20, 8);
        builder.Property(x => x.Accession).HasMaxLength(25);
        builder.Property(x => x.Form).HasMaxLength(10);
        builder.Property(x => x.DateBasis).HasMaxLength(12);
        builder.Property(x => x.FigureNotes).HasColumnType("jsonb");
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
        builder.HasOne<OfficialCompany>().WithMany().HasForeignKey(x => x.CompanyId);

        // A row belongs to an instrument (Yahoo) or to an official company (SEC, ESEF), never to both and never to neither.
        builder.ToTable(t => t.HasCheckConstraint("ck_fundamental_years_owner", "(instrument_id IS NULL) <> (company_id IS NULL)"));

        // One current row per instrument-year and source, and per company-year and source; the superseded ones are history.
        builder.HasIndex(x => new { x.InstrumentId, x.FiscalYear, x.Source }).IsUnique().HasFilter("superseded_at IS NULL AND instrument_id IS NOT NULL").HasDatabaseName("ux_fundamental_years_current");
        builder.HasIndex(x => new { x.CompanyId, x.FiscalYear, x.Source }).IsUnique().HasFilter("superseded_at IS NULL AND company_id IS NOT NULL").HasDatabaseName("ux_fundamental_years_company_current");
        builder.HasIndex(x => new { x.InstrumentId, x.FiscalYear });
        builder.HasIndex(x => new { x.CompanyId, x.FiscalYear, x.FiledOn });
    }
}
