namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>Pending movements of the period, apart: a count and a signed net that are never added to a total (docs/decisions/0010-pending-in-totals.md).</summary>
public sealed record PendingDto(int Count, decimal Net);
