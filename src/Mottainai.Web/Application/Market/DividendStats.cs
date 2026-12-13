namespace Mottainai.Web.Application.Market;

/// <summary>What the source itself reports about dividends: the annual rate, the payout ratio and the next ex-dividend date. Absent for assets that pay none.</summary>
public sealed record DividendStats(decimal? AnnualRate, decimal? Yield, decimal? PayoutRatio, DateOnly? NextExDate);
