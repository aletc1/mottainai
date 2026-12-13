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

    public string? LogoUrl { get; set; }

    public string[] Derivatives { get; set; } = [];

    public int? PopularityRank { get; set; }

    public required string SearchText { get; set; }

    public bool IsActive { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
