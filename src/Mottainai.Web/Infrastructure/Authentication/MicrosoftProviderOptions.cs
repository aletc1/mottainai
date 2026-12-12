namespace Mottainai.Web.Infrastructure.Authentication;

public sealed class MicrosoftProviderOptions : ProviderOptions
{
    /// <summary>
    /// Redeem the authorization code with the managed identity (a federated credential on the app registration) instead of a client secret.
    /// Microsoft documents this for the identity, not for personal-account users on /common, so it is opt-in.
    /// </summary>
    public bool UseManagedIdentity { get; set; }
}
