namespace Mottainai.Web.Controllers.Requests;

public sealed record DashboardCardRowRequest(string? Label, Guid? CategoryId, Guid? TagId, string? Sign);
