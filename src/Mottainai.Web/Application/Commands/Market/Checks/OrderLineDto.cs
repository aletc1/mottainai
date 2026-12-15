namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>One line of "Before you place an order", computed live from the market's hours (never stored): <c>market-closed</c>, <c>market-break</c>, <c>session-edge</c>, <c>hours-unavailable</c> or <c>core-satellite</c>.</summary>
public sealed record OrderLineDto(string Key, string Level, IReadOnlyDictionary<string, decimal> Figures, IReadOnlyDictionary<string, string> Labels);
