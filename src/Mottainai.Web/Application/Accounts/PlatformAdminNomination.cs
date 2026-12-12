namespace Mottainai.Web.Application.Accounts;

/// <summary>
/// The one place an e-mail grants anything, so it is strict. An address only <i>nominates</i> a person, and only if the provider vouches for it:
/// Google through <c>email_verified</c>; Microsoft only for personal accounts, whose address Microsoft owns (an Entra tenant administrator can set
/// any e-mail on a work account, the "nOAuth" class). The caller also requires that no platform administrator exists yet.
/// </summary>
public static class PlatformAdminNomination
{
    public static bool IsNominated(ExternalIdentity identity, IReadOnlyList<string> nominatedEmails)
    {
        if (string.IsNullOrWhiteSpace(identity.Email) || !nominatedEmails.Any(e => string.Equals(e.Trim(), identity.Email.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return identity.Provider switch
        {
            AuthProviders.Google => identity.EmailVerified,
            AuthProviders.Microsoft => string.Equals(identity.MicrosoftTenantId, AuthProviders.MicrosoftPersonalTenantId, StringComparison.OrdinalIgnoreCase),
            _ => false,
        };
    }
}
