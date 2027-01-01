namespace Mottainai.Web.Controllers.Requests;

public sealed record CreateCardRequest(Guid SettlementAccountId, string? Name, string? SettlementText);
