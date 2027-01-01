namespace Mottainai.Web.Application.Cards;

/// <summary>A movement of a card. <c>Amount</c> is signed as the app signs money: a purchase is negative.</summary>
public sealed record CardPurchase(DateOnly Date, decimal Amount);
