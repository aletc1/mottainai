namespace Mottainai.Web.Infrastructure.Authentication;

public class ProviderOptions
{
    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    /// <summary>The OIDC authority (issuer URL). Overridden only to point at the mock provider.</summary>
    public string? Authority { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(Authority);
}
