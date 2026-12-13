namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// What a typical period of this length looks like: the mean of the full months before the period (up to 12, <paramref name="MonthsUsed"/> of them), scaled to the period's length. While the period is
/// still running <paramref name="ToDate"/> is the same typical period scaled to the days gone by, to read the to-date figures against; it is null for a finished period.
/// </summary>
public sealed record AverageDto(int MonthsUsed, CashflowDto Value, CashflowDto? ToDate = null);
