namespace Mottainai.Web.Infrastructure.Authentication;

public static class AuthPolicies
{
    /// <summary>Signed in (a family member or the platform administrator).</summary>
    public const string Authenticated = "Authenticated";

    /// <summary>A member of a family. This is the fallback policy: every endpoint needs it unless it says otherwise.</summary>
    public const string Member = "Member";

    public const string Owner = "Owner";

    public const string PlatformAdmin = "PlatformAdmin";

    /// <summary>An MCP connection: a principal the <c>/mcp</c> guard built from a valid bearer token, bound to a tenant and still a member of it.</summary>
    public const string Mcp = "Mcp";
}
