namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>A fiscal year and the day it ended.</summary>
public sealed record YearEnd(int FiscalYear, DateOnly PeriodEnd);
