namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>
/// Headers describing the end user's own request. Send them only when the user is present; background fetches send none.
/// Banks that require them need all of the ones they list, otherwise the API answers <c>PSU_HEADER_NOT_PROVIDED</c>.
/// </summary>
public sealed record PsuHeaders(string? IpAddress, string? UserAgent, string? AcceptLanguage);
