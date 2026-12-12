namespace Mottainai.Web.Infrastructure.Authentication;

public static class AuthPolicies
{
    /// <summary>Signed in (a family member or the platform administrator).</summary>
    public const string Authenticated = "Authenticated";

    /// <summary>A member of a family. This is the fallback policy: every endpoint needs it unless it says otherwise.</summary>
    public const string Member = "Member";

    public const string Owner = "Owner";

    public const string PlatformAdmin = "PlatformAdmin";
}
