namespace Mottainai.Web.Application.Market;

/// <summary>The few market settings the API reports to an administrator.</summary>
public interface IMarketSettings
{
    bool AllowPersonalUseSources { get; }

    /// <summary>How many instruments people may add by ISIN in a rolling day, whoever asks: a guard on the shared catalogue, not a quota per person.</summary>
    int IsinLookupsPerDay { get; }

    /// <summary>The size threshold (euros) of the fundamentals universe, for the coverage the administrator sees.</summary>
    decimal FundamentalsMinMarketCapEur { get; }

    /// <summary>The home markets (MIC to region, exchange codes and Yahoo suffix): the defaults with <c>Market:HomeMarkets</c> on top.</summary>
    IReadOnlyDictionary<string, HomeMarket> HomeMarketTable();
}
