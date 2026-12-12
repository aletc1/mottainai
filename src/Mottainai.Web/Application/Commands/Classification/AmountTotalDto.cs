namespace Mottainai.Web.Application.Commands.Classification;

/// <summary>A signed total (credits positive) and how many movements make it, in one currency. Amounts of different currencies are never added.</summary>
public sealed record AmountTotalDto(string Currency, decimal Total, int Count);
