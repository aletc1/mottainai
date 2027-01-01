namespace Mottainai.Web.Application.Cards;

/// <summary>A debit of the settlement account that pays a card's bill. <c>Amount</c> is positive.</summary>
public sealed record CardCharge(DateOnly Date, decimal Amount);
