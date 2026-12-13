namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>The same period a year earlier (to the same day, when the period is still running). <paramref name="Partial"/> means the history starts inside it, so it is a lower bound.</summary>
public sealed record ComparisonDto(DateOnly From, DateOnly To, bool Partial, CashflowDto Value);
