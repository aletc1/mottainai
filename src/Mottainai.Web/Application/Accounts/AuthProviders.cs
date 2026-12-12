namespace Mottainai.Web.Application.Accounts;

/// <summary>The only two ways to sign in. The values are also the scheme names, the login-table provider and the <c>provider</c> query value.</summary>
public static class AuthProviders
{
    public const string Google = "google";

    public const string Microsoft = "microsoft";

    /// <summary>The tenant id Microsoft gives every personal (consumer) account. Microsoft owns and verifies the e-mail of those accounts.</summary>
    public const string MicrosoftPersonalTenantId = "9188040d-6c67-4c5b-b112-36a304b66dad";

    public static bool IsKnown(string? provider) => provider is Google or Microsoft;
}
