using Azure.Identity;
using Azure.Security.KeyVault.Keys.Cryptography;
using Microsoft.Extensions.Http.Resilience;
using Mottainai.Web.Infrastructure.EnableBanking.Signing;

namespace Mottainai.Web.Infrastructure.EnableBanking;

public static class EnableBankingServiceCollectionExtensions
{
    public const string BaseUrl = "https://api.enablebanking.com/";

    /// <summary>
    /// Registers the options (an empty application list is valid, so hosts without connectors still start), the JWT
    /// factory and the typed client.
    /// </summary>
    public static IHostApplicationBuilder AddEnableBanking(this IHostApplicationBuilder builder)
    {
        builder.Services.AddOptions<EnableBankingOptions>()
            .Bind(builder.Configuration.GetSection(EnableBankingOptions.SectionName))
            .Validate(HasValidApps, "Every EnableBanking:Apps entry needs a unique Name (letters, digits, '.', '_' or '-'), an AppId and a PrivateKeyPath.")
            .ValidateOnStart();

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<EnableBankingJwtFactory>();
        builder.AddJwtSigner();
        builder.Services.AddSingleton<EnableBankingJwtProvider>();

        // RemoveAllResilienceHandlers is marked experimental (EXTEXP0001). It is the only supported way to replace the
        // ServiceDefaults handler for one client; revisit when it stabilises.
#pragma warning disable EXTEXP0001
        builder.Services.AddHttpClient<EnableBankingClient>(client =>
            {
                client.BaseAddress = new Uri(BaseUrl);

                // HttpClient.Timeout (100 s) wraps the whole resilience pipeline and would cut its own timeouts short.
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            // The ServiceDefaults handler retries POSTs and gives up after ~10 s. Neither is acceptable here: a retried
            // POST /sessions would reuse a single-use code, and transaction pages can be slow.
            .RemoveAllResilienceHandlers()
            .AddStandardResilienceHandler(options =>
            {
                options.Retry.DisableForUnsafeHttpMethods();
                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(60);
                options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(120);
                options.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(3);
            });
#pragma warning restore EXTEXP0001

        return builder;
    }

    /// <summary>
    /// <c>EnableBanking:Signer</c> picks the signer; unset, it is Key Vault when <c>KeyVault:Uri</c> is configured and a local PEM file otherwise. The Key Vault
    /// signer uses the managed identity of the app (<c>DefaultAzureCredential</c>, like the IBAN key).
    /// </summary>
    private static void AddJwtSigner(this IHostApplicationBuilder builder)
    {
        var vaultUri = builder.Configuration["KeyVault:Uri"];
        var mode = builder.Configuration.GetValue<EnableBankingSignerMode?>($"{EnableBankingOptions.SectionName}:Signer")
            ?? (string.IsNullOrWhiteSpace(vaultUri) ? EnableBankingSignerMode.Pem : EnableBankingSignerMode.KeyVault);

        if (mode == EnableBankingSignerMode.Pem)
        {
            builder.Services.AddSingleton<IJwtSigner, PemJwtSigner>();

            return;
        }

        if (string.IsNullOrWhiteSpace(vaultUri))
        {
            throw new InvalidOperationException("EnableBanking:Signer is KeyVault but KeyVault:Uri is not configured.");
        }

        var credential = new DefaultAzureCredential();
        builder.Services.AddSingleton<IJwtSigner>(_ => new KeyVaultJwtSigner(
            name => new CryptographyClient(new Uri($"{vaultUri.TrimEnd('/')}/keys/{Uri.EscapeDataString(name)}"), credential)));
    }

    private static bool HasValidApps(EnableBankingOptions options) =>
        options.Apps.All(app => !string.IsNullOrWhiteSpace(app.Name)
            // The name becomes a folder in .spike-data and is used in URLs, so it must not contain separators.
            && app.Name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-')
            && !string.IsNullOrWhiteSpace(app.AppId)
            && !string.IsNullOrWhiteSpace(app.PrivateKeyPath))
        && options.Apps.Select(app => app.Name).Distinct(StringComparer.Ordinal).Count() == options.Apps.Count;
}
