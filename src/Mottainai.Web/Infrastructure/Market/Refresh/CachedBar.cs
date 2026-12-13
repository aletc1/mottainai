namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>A bar as kept in <c>market_intraday_cache.bars</c>: a Unix second and the OHLC and volume.</summary>
public sealed record CachedBar(long T, decimal O, decimal H, decimal L, decimal C, long V);
