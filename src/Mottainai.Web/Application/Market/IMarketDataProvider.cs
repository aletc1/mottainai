namespace Mottainai.Web.Application.Market;

/// <summary>
/// Quotes, daily history, dividends and intraday bars of listed instruments, by the provider's own symbol. Yahoo Finance is the only implementation
/// (INV-1); others plug in here later.
/// </summary>
public interface IMarketDataProvider
{
    Task<IReadOnlyList<QuoteSnapshot>> GetQuotesAsync(IReadOnlyList<string> symbols, CancellationToken cancellationToken);

    Task<DailyHistory> GetDailyHistoryAsync(string symbol, CancellationToken cancellationToken);

    Task<IntradaySeries> GetIntradayAsync(string symbol, CancellationToken cancellationToken);

    Task<DividendStats?> GetDividendStatsAsync(string symbol, CancellationToken cancellationToken);
}
