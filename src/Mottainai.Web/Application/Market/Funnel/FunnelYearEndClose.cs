namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>The close of a stock on the last trading day at or before a fiscal year's end (within ten days of it), in the currency the bar was quoted in. Only the valuation range reads it.</summary>
public sealed record FunnelYearEndClose(int FiscalYear, DateOnly Date, decimal Close, string Currency);
