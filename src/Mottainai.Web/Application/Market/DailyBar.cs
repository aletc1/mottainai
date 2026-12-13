namespace Mottainai.Web.Application.Market;

/// <summary><c>AdjClose</c> is the close adjusted for dividends and splits; it equals <c>Close</c> when the source gives no adjustment (indices).</summary>
public sealed record DailyBar(DateOnly Date, decimal? Open, decimal? High, decimal? Low, decimal Close, decimal AdjClose, long? Volume);
