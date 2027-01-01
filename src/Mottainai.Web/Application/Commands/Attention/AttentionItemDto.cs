namespace Mottainai.Web.Application.Commands.Attention;

/// <summary>
/// One thing that needs attention. <paramref name="Kind"/> is <c>reconnect</c>, <c>expiring</c>, <c>failing</c>, <c>review</c> or <c>card</c> (an imported card whose latest ignored bill its movements do not explain; <paramref name="AccountId"/> and the card's name in
/// <paramref name="AspspName"/>, <paramref name="Code"/> <c>no-detail</c> or <c>differs</c>); <paramref name="Severity"/> is <c>urgent</c> or <c>warning</c>.
/// <paramref name="ConnectionId"/> and <paramref name="AspspName"/> are set for the connection kinds; <paramref name="DaysLeft"/> for <c>expiring</c>; <paramref name="Code"/> is a technical code,
/// never bank text; <paramref name="Count"/> is the number of failures in a row (<c>failing</c>) or of movements (<c>review</c>).
/// </summary>
public sealed record AttentionItemDto(string Kind, string Severity, Guid? ConnectionId, string? AspspName, int? DaysLeft, string? Code, int? Count, Guid? AccountId = null);
