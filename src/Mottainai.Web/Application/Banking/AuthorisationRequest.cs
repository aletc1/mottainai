namespace Mottainai.Web.Application.Banking;

/// <summary>Input of <c>POST /auth</c>. <paramref name="State"/> comes back untouched in the redirect and must be bound to user, tenant and connector by the caller.</summary>
public sealed record AuthorisationRequest(
    AspspRef Aspsp,
    DateTimeOffset ValidUntil,
    string State,
    string RedirectUrl,
    string PsuType,
    string? Language = null)
{
    public override string ToString() => nameof(AuthorisationRequest);
}
