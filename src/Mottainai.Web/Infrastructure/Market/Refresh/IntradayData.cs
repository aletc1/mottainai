using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>Today's 1-minute bars of an open market, or the last session's when it is closed. <c>FromCache</c> says whether the source was asked for this call.</summary>
public sealed record IntradayData(IReadOnlyList<IntradayBar> Bars, DateOnly SessionDate, DateTimeOffset FetchedAt, bool FromCache, string? Currency);
