using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Domain.Market;

/// <summary>An instrument of the explorer: a stock, ETF, crypto, index, commodity or the cash account. Global reference data, not tenant data (docs/decisions/0017-market-data-global-reference.md). The explorer columns are kept here, denormalised.</summary>
public sealed class MarketInstrument : ITimestamped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required string Key { get; set; }

    public string? Isin { get; set; }

    public required string Name { get; set; }

    public AssetClass AssetClass { get; set; }

    public ClassOrigin AssetClassOrigin { get; set; }

    public EtpKind? EtpKind { get; set; }

    public string? DisplayTicker { get; set; }

    public string? Subtitle { get; set; }

    public string? Country { get; set; }

    public string? Currency { get; set; }

    public string? Venue { get; set; }

    /// <summary>The market the stock is primarily listed on (a MIC such as XTKS), from Börse Frankfurt's file. Null for what is not a stock.</summary>
    public string? HomeMic { get; set; }

    public HomeMicOrigin? HomeMicOrigin { get; set; }

    /// <summary>Derived from <see cref="HomeMic"/> by <c>HomeMarkets</c>: the region follows the home market, never the ISIN.</summary>
    public HomeRegion? Region { get; set; }

    /// <summary>OpenFIGI's security type of the home listing ("Common Stock", "ADR", "REIT"…): what tells an ordinary share from a depositary receipt or a fund.</summary>
    public string? SecurityType { get; set; }

    /// <summary>The issuer's LEI (GLEIF): what groups the share classes and dual listings of one company.</summary>
    public string? IssuerLei { get; set; }

    public IssuerOrigin? IssuerOrigin { get; set; }

    /// <summary>The official company (SEC CIK or ESEF LEI) whose accounts this stock reads (INV-5); share classes of one company point to the same row.</summary>
    public Guid? OfficialCompanyId { get; set; }

    public OfficialLinkOrigin? OfficialLinkOrigin { get; set; }

    public string? LogoUrl { get; set; }

    public string[] Derivatives { get; set; } = [];

    public int? PopularityRank { get; set; }

    public required string SearchText { get; set; }

    public bool IsActive { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
