namespace Mottainai.Web.Controllers.Requests;

/// <summary>A card as the SPA sends it. On an update a null <c>title</c>, <c>rows</c> or <c>showAllTime</c> leaves that part as it is; on a create a null <c>showAllTime</c> is on.</summary>
public sealed record SaveDashboardCardRequest(string? Title, IReadOnlyList<DashboardCardRowRequest>? Rows, bool? ShowAllTime = null);
