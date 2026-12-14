namespace Mottainai.Web.Application.Market;

/// <summary>
/// Loads what an instrument needs when somebody looks at it (INV-1). Every method returns <c>null</c> when it is fine (or the data is already fresh) and a technical code (<c>rate-limited</c>,
/// <c>not-found</c>, <c>symbol-not-found</c>, <c>not-configured</c>…) when a source failed: the caller then shows what is stored, with its date and a notice. Concurrent calls for the same
/// instrument share one fetch.
/// </summary>
public interface IInstrumentDataLoader
{
    Task<string?> EnsureHistoryAsync(Guid instrumentId, CancellationToken cancellationToken);

    Task<string?> EnsureQuoteAsync(Guid instrumentId, CancellationToken cancellationToken);

    Task<string?> EnsureProfileAsync(Guid instrumentId, CancellationToken cancellationToken);

    Task<string?> EnsureDescriptionAsync(Guid instrumentId, CancellationToken cancellationToken);

    Task<string?> EnsureDividendStatsAsync(Guid instrumentId, CancellationToken cancellationToken);

    /// <summary>A stock's annual accounts, snapshot and classification (INV-4): fetched when never fetched or older than <c>Market:Fundamentals:StaleAfter</c>. Behind the personal-use switch like prices.</summary>
    Task<string?> EnsureFundamentalsAsync(Guid instrumentId, CancellationToken cancellationToken);

    /// <summary>Today's bars while the market is open, the last session's when it is closed; <c>null</c> when there are none.</summary>
    Task<IntradayData?> GetIntradayAsync(Guid instrumentId, CancellationToken cancellationToken);
}
