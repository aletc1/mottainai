namespace Mottainai.Web.Application.Accounts;

public interface IAuthSettings
{
    /// <summary>Addresses that may become the platform administrator at their first verified sign-in. Never committed: Key Vault or user-secrets.</summary>
    IReadOnlyList<string> PlatformAdminEmails { get; }
}
