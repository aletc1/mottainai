namespace Mottainai.Web.Controllers.Requests;

/// <summary>A card as the SPA sends it. On an update a null <c>title</c> or <c>rows</c> leaves that part as it is.</summary>
public sealed record SaveDashboardCardRequest(string? Title, IReadOnlyList<DashboardCardRowRequest>? Rows);
