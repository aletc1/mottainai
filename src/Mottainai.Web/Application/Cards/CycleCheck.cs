namespace Mottainai.Web.Application.Cards;

/// <summary>
/// One bill (the charges booked together) and what explains it. <c>Charged</c> and <c>Purchases</c> are positive amounts of spending; <c>From</c> and <c>To</c> are the first and last purchase
/// date of the cycle, null when there is no detail.
/// </summary>
public sealed record CycleCheck(DateOnly Date, decimal Charged, decimal Purchases, CycleStatus Status, DateOnly? From, DateOnly? To);
