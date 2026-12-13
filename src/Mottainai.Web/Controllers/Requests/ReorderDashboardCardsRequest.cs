namespace Mottainai.Web.Controllers.Requests;

public sealed record ReorderDashboardCardsRequest(IReadOnlyList<Guid>? Ids);
