namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>Spending by how avoidable it is. <paramref name="Unassigned"/> is spending in a category with no nature (and the uncategorised part).</summary>
public sealed record NatureSplitDto(decimal Fixed, decimal Essential, decimal Discretionary, decimal Unassigned);
