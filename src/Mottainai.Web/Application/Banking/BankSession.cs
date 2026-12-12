namespace Mottainai.Web.Application.Banking;

/// <summary>
/// The result of completing an authorisation (<c>POST /sessions</c>). <paramref name="RawJson"/> is the response exactly as received; it holds full IBANs, so it is
/// never persisted or logged as it is (<see cref="RawPayloadSanitizer"/> first).
/// </summary>
public sealed record BankSession(
    string SessionId,
    AspspRef? Aspsp,
    string? PsuType,
    DateTimeOffset? ValidUntil,
    IReadOnlyList<SessionAccountRef> Accounts,
    string RawJson)
{
    public override string ToString() => nameof(BankSession);
}
