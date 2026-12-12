namespace Mottainai.Web.Infrastructure.Authentication;

/// <summary>
/// Issuer check for the Microsoft multi-tenant endpoint. The metadata of /common names its issuer as a template,
/// <c>https://login.microsoftonline.com/{tenantid}/v2.0</c>, so the usual exact comparison can never match. A token is valid only if its issuer is that template
/// with <b>the token's own <c>tid</c></b>: a token from tenant A cannot claim tenant B's issuer. Personal accounts have the fixed tid
/// <c>9188040d-6c67-4c5b-b112-36a304b66dad</c>. A configured issuer without the template (Google, the mock provider) is compared exactly.
/// </summary>
public static class TenantIssuerValidator
{
    private const string Placeholder = "{tenantid}";

    public static bool IsValid(string? tokenIssuer, string? tokenTenantId, IEnumerable<string?> configuredIssuers)
    {
        if (string.IsNullOrEmpty(tokenIssuer))
        {
            return false;
        }

        foreach (var configured in configuredIssuers)
        {
            if (string.IsNullOrEmpty(configured))
            {
                continue;
            }

            if (!configured.Contains(Placeholder, StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(tokenIssuer, configured, StringComparison.Ordinal))
                {
                    return true;
                }

                continue;
            }

            // Only a real GUID can be substituted: no wildcard, no path tricks.
            if (Guid.TryParse(tokenTenantId, out var tenant)
                && string.Equals(tokenIssuer, configured.Replace(Placeholder, tenant.ToString("D"), StringComparison.OrdinalIgnoreCase), StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
