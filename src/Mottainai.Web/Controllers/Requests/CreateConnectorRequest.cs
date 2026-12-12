namespace Mottainai.Web.Controllers.Requests;

public sealed record CreateConnectorRequest(string Name, int? Capacity);
