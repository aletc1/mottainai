namespace Mottainai.Web.Infrastructure.Authentication;

/// <summary>The claims of our own session ticket. Provider claims never enter it.</summary>
public static class AuthClaims
{
    public const string TenantId = "mottainai:tenant";
}
