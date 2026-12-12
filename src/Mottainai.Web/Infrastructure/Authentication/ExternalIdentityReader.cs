using System.Security.Claims;
using Mottainai.Web.Application.Accounts;

namespace Mottainai.Web.Infrastructure.Authentication;

/// <summary>Reduces a validated id_token to an <see cref="ExternalIdentity"/>. The key is the provider's stable id (never the e-mail); a token without it is refused.</summary>
public static class ExternalIdentityReader
{
    public static ExternalIdentity? Read(string provider, ClaimsPrincipal principal)
    {
        string? Claim(string type) => principal.FindFirst(type)?.Value;

        var email = Truncate(Claim("email"), 256);
        var name = Truncate(Claim("name"), 200);

        switch (provider)
        {
            case AuthProviders.Google:
            {
                var sub = Claim("sub");
                var verified = string.Equals(Claim("email_verified"), "true", StringComparison.OrdinalIgnoreCase);
                return string.IsNullOrWhiteSpace(sub) ? null : new ExternalIdentity(provider, sub, email, verified, name, null);
            }

            case AuthProviders.Microsoft:
            {
                // An object id is unique inside a tenant only, so the identity is the pair.
                var tid = Claim("tid");
                var oid = Claim("oid");
                if (!Guid.TryParse(tid, out var tenant) || !Guid.TryParse(oid, out var objectId))
                {
                    return null;
                }

                return new ExternalIdentity(provider, $"{tenant:D}:{objectId:D}", email, false, name, tenant.ToString("D"));
            }

            default:
                return null;
        }
    }

    private static string? Truncate(string? value, int length) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is { Length: > 0 } trimmed ? (trimmed.Length <= length ? trimmed : trimmed[..length]) : null;
}
