namespace Mottainai.Web.Application.Market;

/// <summary>
/// A source of annual company figures for one listed symbol (INV-4: Yahoo Finance for Germany, Switzerland and the regions the official bulk sources do not reach). Implementations fail
/// with a <see cref="MarketSourceException"/> carrying a technical code, never with the source's text.
/// </summary>
public interface IFundamentalsSource
{
    Task<FundamentalsData> GetAsync(string symbol, CancellationToken cancellationToken);
}
