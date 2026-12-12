namespace Mottainai.Web.Application.Banking;

/// <summary>
/// The end user's own request, sent as <c>Psu-*</c> headers. The caller passes it explicitly and only when the user is present: background work sends none.
/// A bank that requires PSU headers needs all the ones it lists (all or none), so the common ones are required here.
/// </summary>
public sealed record PsuContext(
    string IpAddress,
    string UserAgent,
    string? Referer = null,
    string? Accept = null,
    string? AcceptCharset = null,
    string? AcceptEncoding = null,
    string? AcceptLanguage = null,
    string? GeoLocation = null)
{
    // The address of a person: never printed by accident.
    public override string ToString() => nameof(PsuContext);
}
