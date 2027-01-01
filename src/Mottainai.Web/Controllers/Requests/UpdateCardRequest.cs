namespace Mottainai.Web.Controllers.Requests;

public sealed record UpdateCardRequest(string? Name, string? SettlementText, DateOnly? PurchasesFrom, DateOnly? ChargesIgnoredFrom);
