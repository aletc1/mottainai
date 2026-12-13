namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>Spending by how avoidable it is (<paramref name="Variable"/> follows income: income tax, VAT). <paramref name="Unassigned"/> is spending in a category with no nature (and the uncategorised part).</summary>
public sealed record NatureSplitDto(decimal Fixed, decimal Essential, decimal Discretionary, decimal Variable, decimal Unassigned);
