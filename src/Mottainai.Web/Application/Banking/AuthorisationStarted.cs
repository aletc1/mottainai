namespace Mottainai.Web.Application.Banking;

/// <summary>Where to send the user to authenticate at the bank. The URL is one-time and is never logged.</summary>
public sealed record AuthorisationStarted(string Url, string AuthorizationId)
{
    public override string ToString() => nameof(AuthorisationStarted);
}
