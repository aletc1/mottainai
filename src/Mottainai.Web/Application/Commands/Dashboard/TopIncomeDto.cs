namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// One source of income for the period, by the category the money was booked under (salary, dividends…), and what it usually is (<paramref name="Average"/>, null without history; <paramref name="AverageToDate"/>
/// while the period runs). A null <paramref name="NodeId"/> is the uncategorised credits.
/// </summary>
public sealed record TopIncomeDto(Guid? NodeId, string Name, string? Color, decimal Income, decimal? Average, int Count, decimal? AverageToDate = null);
