namespace Mottainai.Web.Infrastructure.Authentication;

/// <summary>
/// Configuration section <c>Auth</c>. Secrets (client secrets, the platform-admin e-mail) come from Key Vault (<c>Auth--...</c>) or user-secrets and are never
/// committed. A provider whose client id is empty is not registered, so its login answers "unavailable".
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>The public origin users reach (<c>https://host</c>, no trailing slash). Used for the OIDC redirect_uri and the Origin check, instead of trusting a forwarded host.</summary>
    public string? PublicOrigin { get; set; }

    public ProviderOptions Google { get; set; } = new() { Authority = "https://accounts.google.com" };

    public MicrosoftProviderOptions Microsoft { get; set; } = new() { Authority = "https://login.microsoftonline.com/common/v2.0" };

    /// <summary>Addresses that may become the platform administrator at their first verified sign-in. Never committed.</summary>
    public List<string> PlatformAdminEmails { get; set; } = [];

    /// <summary>
    /// Local mode for development and the end-to-end tests: plain-HTTP provider metadata (the mock OIDC provider) and a non-prefixed antiforgery cookie.
    /// Startup refuses it unless <see cref="PublicOrigin"/> is on <c>http://localhost</c>.
    /// </summary>
    public bool AllowInsecureProviders { get; set; }

    /// <summary>Sliding idle timeout of a session.</summary>
    public int SessionIdleDays { get; set; } = 7;

    /// <summary>Absolute maximum life of a session, however active.</summary>
    public int SessionAbsoluteDays { get; set; } = 30;

    /// <summary>Per client address, for every <c>/auth</c> request (the session check of every page load counts, so a family behind one address needs room).</summary>
    public int AuthRequestsPerMinute { get; set; } = 120;

    /// <summary>Per client address, for creating and previewing invitations: tight, because this is where a token could be guessed.</summary>
    public int InvitationRequestsPerMinute { get; set; } = 10;
}
