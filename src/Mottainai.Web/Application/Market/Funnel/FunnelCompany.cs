using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// What the screen knows about one stock, read from the stored tables: plain values, so the screen is a pure function of them. <c>Years</c> are the current accounts, one row per fiscal year (the
/// official source before Yahoo), <c>OfficialCompanyId</c> is the SEC or ESEF company whose accounts it reads (INV-5: what groups two share classes that have no LEI), and the market figures are the ones of the nightly job (the cap and the price of the same batched quote).
/// </summary>
public sealed record FunnelCompany(
    Guid InstrumentId,
    string Key,
    bool IsActive,
    string? SecurityType,
    bool HasSymbol,
    string? SourceIndustry,
    HomeRegion? Region,
    string? Country,
    string? SectorKey,
    string? IndustryKey,
    ClassificationOrigin? ClassificationOrigin,
    string? IssuerLei,
    decimal? MarketCapEur,
    decimal? MarketCap,
    string? MarketCapCurrency,
    DateTimeOffset? MarketCapAt,
    decimal? Price,
    DateTimeOffset? PriceAt,
    IReadOnlyList<MarketFundamentalYear> Years,
    Guid? OfficialCompanyId = null);
