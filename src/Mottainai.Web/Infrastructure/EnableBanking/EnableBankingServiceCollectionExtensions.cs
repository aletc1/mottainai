using Microsoft.Extensions.Http.Resilience;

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

    private static bool HasValidApps(EnableBankingOptions options) =>
        options.Apps.All(app => !string.IsNullOrWhiteSpace(app.Name)
            // The name becomes a folder in .spike-data and is used in URLs, so it must not contain separators.
            && app.Name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-')
            && !string.IsNullOrWhiteSpace(app.AppId)
            && !string.IsNullOrWhiteSpace(app.PrivateKeyPath))
        && options.Apps.Select(app => app.Name).Distinct(StringComparer.Ordinal).Count() == options.Apps.Count;
}
