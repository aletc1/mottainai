namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// A top-level category's spending for the period and what it usually is (<paramref name="Average"/>, null without history). While the period runs <paramref name="AverageToDate"/> is the usual scaled to the days
/// gone by. A null <paramref name="NodeId"/> is the uncategorised part.
/// </summary>
public sealed record TopCategoryDto(Guid? NodeId, string Name, string? Color, decimal Spending, decimal? Average, int Count, decimal? AverageToDate = null);
