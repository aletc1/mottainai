namespace Mottainai.Web.Domain.Market;

/// <summary>A block of the asset page. A block that does not apply to the asset class is hidden; one that applies but has no data says "Sin datos" with the reason.</summary>
public enum PageBlock
{
    /// <summary>The warning checks of a stock (INV-7), right under the header: five questions with their traffic lights, then "Before you place an order". Loaded by the page from its own endpoint.</summary>
    Checks,
    Chart,
    Quote,
    Risk,
    Simulator,
    Dividends,
    KeyData,
    /// <summary>A stock's annual accounts: the last fiscal years of revenue, operating income, net income, free cash flow, net debt and diluted shares (INV-4).</summary>
    AnnualAccounts,
    About,
    /// <summary>The family's saved analysis of the instrument, written by its Claude (INV-2). Shown for every class.</summary>
    Analysis,
    Catalogue,
    /// <summary>A stock's place in the weekly funnel (INV-8), right after the checks: where it stands this week and why, its valuation range and its path through the last runs. Loaded by the page from its own endpoint.</summary>
    Funnel,
}
