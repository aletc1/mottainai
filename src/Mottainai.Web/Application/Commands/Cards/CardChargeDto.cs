namespace Mottainai.Web.Application.Commands.Cards;

/// <summary>A bill that no longer counts and whether the card's movements explain it. <paramref name="Status"/> is <c>Matched</c>, <c>Differs</c> or <c>NoDetail</c>.</summary>
public sealed record CardChargeDto(DateOnly Date, decimal Charged, decimal Purchases, string Status, DateOnly? From, DateOnly? To);
