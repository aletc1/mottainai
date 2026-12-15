namespace Mottainai.Web.Application.Market.Checks;

/// <summary>The last stored close and the close a year before it (the last one on or before that day, no more than a week earlier): what the 12-month rise or fall is made of.</summary>
public sealed record CheckMoves(DateOnly LastDate, decimal LastClose, DateOnly BaseDate, decimal BaseClose);
