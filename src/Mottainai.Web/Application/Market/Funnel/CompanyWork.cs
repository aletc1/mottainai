using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>One company's working state while the screen runs: its accounts reduced to one currency, and what each stage worked out. Internal to the engine.</summary>
internal sealed class CompanyWork(FunnelCompany company, IReadOnlyList<MarketFundamentalYear> years)
{
    public FunnelCompany Company { get; } = company;

    /// <summary>One row per fiscal year, oldest first, all in the currency of the latest year.</summary>
    public IReadOnlyList<MarketFundamentalYear> Years { get; } = years;

    public MarketFundamentalYear Latest => Years[^1];

    public string Currency => Latest.Currency;

    public string SectorKey => Company.SectorKey!;

    public decimal? NetDebt { get; set; }

    public string? NetDebtBasis { get; set; }

    public decimal? Ebitda { get; set; }

    public string? EbitdaBasis { get; set; }

    public decimal? NetDebtEbitda { get; set; }

    public decimal? ShareGrowth { get; set; }

    public string? SharesBasis { get; set; }

    public string? FcfRule { get; set; }

    public decimal? FcfCv { get; set; }

    public decimal? Quality { get; set; }

    public decimal? FcfYield { get; set; }

    /// <summary>Null when the EBITDA is not positive: such a company is ranked last on this metric.</summary>
    public decimal? EvEbitda { get; set; }

    public decimal? CapAccounts { get; set; }

    public decimal? PriceAccounts { get; set; }

    public string PeerLevel { get; set; } = "sector";

    public FunnelEvaluation Evaluation { get; set; } = null!;
}
