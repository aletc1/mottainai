namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>A top-level category's spending for the period and what it usually is (<paramref name="Average"/>, null without history). A null <paramref name="NodeId"/> is the uncategorised part.</summary>
public sealed record TopCategoryDto(Guid? NodeId, string Name, string? Color, decimal Spending, decimal? Average, int Count);
