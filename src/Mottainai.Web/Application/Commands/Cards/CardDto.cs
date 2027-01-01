namespace Mottainai.Web.Application.Commands.Cards;

/// <summary>An imported card: how its bill is recognised, from when, what it holds and what explains each bill.</summary>
public sealed record CardDto(
    Guid Id,
    string Name,
    Guid? SettlementAccountId,
    string SettlementText,
    DateOnly? PurchasesFrom,
    DateOnly? ChargesIgnoredFrom,
    string Currency,
    int Movements,
    DateOnly? FirstMovement,
    DateOnly? LastMovement,
    IReadOnlyList<CardChargeDto> Charges);
