using System.Net;
using Azure.Identity;
using Azure.Security.KeyVault.Certificates;
using Azure.Security.KeyVault.Keys.Cryptography;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Infrastructure.EnableBanking.Adapters;
using Mottainai.Web.Infrastructure.EnableBanking.Keys;
using Mottainai.Web.Infrastructure.EnableBanking.Signing;
using Polly;
using Polly.Timeout;

namespace Mottainai.Web.Infrastructure.EnableBanking;

public static class EnableBankingServiceCollectionExtensions
{
    public const string BaseUrl = "https://api.enablebanking.com/";

    /// <summary>
    /// Registers the options (an empty application list is valid, so hosts without connectors still start), the JWT
    /// signer and provider and the typed client with its pipeline.
    /// </summary>
    public static IHostApplicationBuilder AddEnableBanking(this IHostApplicationBuilder builder)
    {
        builder.Services.AddOptions<EnableBankingOptions>()
            .Bind(builder.Configuration.GetSection(EnableBankingOptions.SectionName))
            .Validate(HasValidApps, "Every EnableBanking:Apps entry needs a unique Name (letters, digits, '.', '_' or '-'), an AppId and a PrivateKeyPath.")
            .ValidateOnStart();

        builder.Services.AddSingleton(TimeProvider.System);
        builder.AddJwtSigner();
        builder.AddConnectorKeys();
        builder.Services.AddSingleton<EnableBankingJwtProvider>();
        builder.Services.AddTransient<IConnectorKeyDiagnostics, ConnectorKeyDiagnostics>(); // temporary, S5
        builder.Services.AddTransient<EnableBankingTelemetryHandler>();
        builder.Services.AddSingleton<IAspspAdapter, MockAspspAdapter>();
        builder.Services.AddSingleton<AspspAdapterRegistry>();

        // Transient: the provider holds a typed client, whose handler chain the factory rotates.
        builder.Services.AddTransient<IBankDataProvider, EnableBankingBankDataProvider>();

        // RemoveAllResilienceHandlers is marked experimental (EXTEXP0001). It is the only supported way to replace the
        // ServiceDefaults handler for one client; revisit when it stabilises.
#pragma warning disable EXTEXP0001
        builder.Services.AddHttpClient<EnableBankingClient>((provider, client) =>
            {
                client.BaseAddress = new Uri(provider.GetRequiredService<IOptions<EnableBankingOptions>>().Value.BaseUrl);

                // HttpClient.Timeout (100 s) wraps the whole resilience pipeline and would cut its own timeouts short.
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            // The default logging prints every URL, query string included (date_from, continuation_key): the telemetry handler replaces it.
            .RemoveAllLoggers()
            // The ServiceDefaults handler retries POSTs and gives up after ~10 s. Neither is acceptable here: a retried
            // POST /sessions would reuse a single-use code, and transaction pages can be slow.
            .RemoveAllResilienceHandlers()
            .AddHttpMessageHandler<EnableBankingTelemetryHandler>()
            .AddResilienceHandler("enable-banking", (pipeline, context) =>
                ConfigureResilience(pipeline, context.ServiceProvider.GetRequiredService<IOptions<EnableBankingOptions>>().Value));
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
        var credential = new DefaultAzureCredential();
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

        builder.Services.AddSingleton<IJwtSigner>(_ => new KeyVaultJwtSigner(
            name => new CryptographyClient(new Uri($"{vaultUri.TrimEnd('/')}/keys/{Uri.EscapeDataString(name)}"), credential)));
    }

    /// <summary>The vault is reached with the managed identity of the app, as for the IBAN key; without <c>KeyVault:Uri</c> creating keys is not possible and says so.</summary>
    private static void AddConnectorKeys(this IHostApplicationBuilder builder)
    {
        var vaultUri = builder.Configuration["KeyVault:Uri"];
        var localKeysPath = builder.Configuration[$"{EnableBankingOptions.SectionName}:LocalKeys:Path"];
        if (!string.IsNullOrWhiteSpace(vaultUri) && !string.IsNullOrWhiteSpace(localKeysPath))
        {
            // Local PEM files hold readable private keys: with a vault configured (Azure) that must never be possible.
            throw new InvalidOperationException("EnableBanking:LocalKeys:Path cannot be used together with KeyVault:Uri.");
        }

        if (string.IsNullOrWhiteSpace(vaultUri))
        {
            // Development gets local keys by default; anything else (the end-to-end tests run as Production) must ask for them with a path.
            if (builder.Environment.IsDevelopment() || !string.IsNullOrWhiteSpace(localKeysPath))
            {
                builder.Services.AddSingleton<IConnectorKeyService, LocalConnectorKeyService>();
            }
            else
            {
                builder.Services.AddSingleton<IConnectorKeyService, UnconfiguredConnectorKeyService>();
            }

            return;
        }

        builder.Services.AddSingleton<IKeyVaultCertificates>(_ => new AzureKeyVaultCertificates(new CertificateClient(new Uri(vaultUri), new DefaultAzureCredential())));
        builder.Services.AddSingleton<IConnectorKeyService, KeyVaultConnectorKeyService>();
    }

    /// <summary>
    /// Total timeout, then retry, then a generous timeout per attempt (some banks take a minute for a page). There is no circuit breaker on purpose: one client
    /// serves every bank, so one bank failing would otherwise cut off all the others. Only GETs are retried (5xx, 408, network errors and timeouts); a 429 is
    /// retried only when the bank asked for a short wait, otherwise the caller gets <c>AspspRateLimited</c> at once; a 5xx with a long <c>Retry-After</c> is not retried either.
    /// </summary>
    private static void ConfigureResilience(ResiliencePipelineBuilder<HttpResponseMessage> pipeline, EnableBankingOptions options)
    {
        pipeline.AddTimeout(TimeSpan.FromMinutes(5));

        var retry = new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = 3,
            Delay = options.RetryDelay,
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            ShouldRetryAfterHeader = true,
            ShouldHandle = args =>
            {
                if (args.Outcome.Exception is HttpRequestException or TimeoutRejectedException)
                {
                    return ValueTask.FromResult(true);
                }

                if (args.Outcome.Result is not { } response)
                {
                    return ValueTask.FromResult(false);
                }

                var transient = (int)response.StatusCode >= 500 || response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests;
                if (!transient)
                {
                    return ValueTask.FromResult(false);
                }

                // A bank that asks for a long wait (on a 429 or on a 5xx alike) is not waited for in-process: the caller is told at once.
                var wait = RetryAfter.From(response, TimeProvider.System.GetUtcNow());
                var worthWaiting = response.StatusCode == HttpStatusCode.TooManyRequests ? wait is { } short429 && short429 <= RetryAfter.MaxInProcess : wait is null || wait <= RetryAfter.MaxInProcess;

                return ValueTask.FromResult(worthWaiting);
            },
        };

        // After ShouldHandle is set: it wraps the predicate above.
        retry.DisableForUnsafeHttpMethods();
        pipeline.AddRetry(retry);

        pipeline.AddTimeout(TimeSpan.FromSeconds(90));
    }

    private static bool HasValidApps(EnableBankingOptions options) =>
        options.Apps.All(app => !string.IsNullOrWhiteSpace(app.Name)
            // The name becomes a folder in .spike-data and is used in URLs, so it must not contain separators.
            && app.Name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-')
            && !string.IsNullOrWhiteSpace(app.AppId)
            && !string.IsNullOrWhiteSpace(app.PrivateKeyPath))
        && options.Apps.Select(app => app.Name).Distinct(StringComparer.Ordinal).Count() == options.Apps.Count;
}
