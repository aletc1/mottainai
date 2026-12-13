namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// What a typical period of this length looks like: the mean of the full months before the period (up to 12, <paramref name="MonthsUsed"/> of them), scaled to the period's length. For a period that is
/// still running it is the whole period, to read against the to-date figures as a reference.
/// </summary>
public sealed record AverageDto(int MonthsUsed, CashflowDto Value);
