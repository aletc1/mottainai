namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>How many movements and how much, in one currency: amounts of different currencies are never added.</summary>
public sealed record CurrencyTotalDto(string Currency, int Count, decimal Total);
