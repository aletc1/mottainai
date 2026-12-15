using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Infrastructure.Market.Catalogue;
using Mottainai.Web.Infrastructure.Market.Sources;
using Mottainai.Web.Infrastructure.Market.Sources.Sec;
using Mottainai.Web.Infrastructure.Market.Sources.XbrlOrg;
using Polly;

namespace Mottainai.Web.Infrastructure.Market;

public static class MarketServiceCollectionExtensions
{
    /// <summary>
    /// Registers the market data sources: one typed client per source, each with its own pace, retries on GET only and no logging (a market URL carries symbols and keys).
    /// A source without its key is reported <c>not-configured</c> when called, so a host without keys still starts.
    /// </summary>
    public static IHostApplicationBuilder AddMarketSources(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddOptions<MarketOptions>().Bind(builder.Configuration.GetSection(MarketOptions.SectionName));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IMarketSettings, MarketSettings>();
        services.AddSingleton<ICheckSettings, CheckSettings>();
        services.AddSingleton<MarketSourceHealthRecorder>();
        services.AddSingleton<IMarketSourceHealth>(sp => sp.GetRequiredService<MarketSourceHealthRecorder>());
        services.AddSingleton<MarketRateLimiters>();
        services.AddSingleton<YahooSession>();

        // The cookie jar must be shared by every Yahoo client: the crumb is tied to the cookie.
        static SocketsHttpHandler YahooHandler(IServiceProvider sp) => new() { UseCookies = true, CookieContainer = sp.GetRequiredService<YahooSession>().Cookies, AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) };
        services.AddSource<IMarketDataProvider, YahooMarketDataProvider>(MarketSources.Yahoo).ConfigurePrimaryHttpMessageHandler(YahooHandler);
        services.AddSource<IFundamentalsSource, YahooFundamentalsSource>(MarketSources.YahooFundamentals).ConfigurePrimaryHttpMessageHandler(YahooHandler);
        services.AddSource<FinnhubProfileSource, FinnhubProfileSource>(MarketSources.Finnhub);
        services.AddSource<FmpProfileSource, FmpProfileSource>(MarketSources.Fmp);
        services.AddTransient<ICompanyProfileSource>(sp => sp.GetRequiredService<FinnhubProfileSource>());
        services.AddTransient<ICompanyProfileSource>(sp => sp.GetRequiredService<FmpProfileSource>());
        services.AddSource<IAssetDescriptionSource, WikipediaDescriptionSource>(MarketSources.Wikipedia, absoluteAddresses: true);
        services.AddSource<IFxRateSource, EcbFxRateSource>(MarketSources.Ecb);
        services.AddSource<ISymbolResolver, OpenFigiSymbolResolver>(MarketSources.OpenFigi);
        services.AddSource<IXetraInstrumentSource, XetraInstrumentSource>(MarketSources.Xetra, absoluteAddresses: true);
        services.AddSource<IFrankfurtInstrumentSource, FrankfurtInstrumentSource>(MarketSources.Frankfurt, absoluteAddresses: true);
        services.AddSource<IIssuerLeiSource, GleifIssuerLeiSource>(MarketSources.Gleif, absoluteAddresses: true);
        services.AddSource<ISecFilingsSource, SecFilingsSource>(MarketSources.Sec, absoluteAddresses: true);
        services.AddSource<IEuropeanFilingsSource, FilingsXbrlOrgSource>(MarketSources.XbrlOrg);
        services.AddSource<IWikidataIndustrySource, WikidataIndustrySource>(MarketSources.WikidataQuery);
        services.AddSingleton(MarketSeed.Load());
        services.AddTransient<IBrokerCatalogSource, XetraSeedCatalogueSource>();

        return builder;
    }

    // RemoveAllResilienceHandlers is marked experimental (EXTEXP0001); it is the supported way to replace the ServiceDefaults handler for one client.
#pragma warning disable EXTEXP0001
    private static IHttpClientBuilder AddSource<TService, TImplementation>(this IServiceCollection services, string source, bool absoluteAddresses = false)
        where TService : class
        where TImplementation : class, TService =>
        AddClient<TService, TImplementation>(services, source, absoluteAddresses);

    private static IHttpClientBuilder AddClient<TService, TImplementation>(IServiceCollection services, string source, bool absoluteAddresses)
        where TService : class
        where TImplementation : class, TService
    {
        var builder = services.AddHttpClient<TService, TImplementation>((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<MarketOptions>>().Value;
                var settings = options.Source(source);
                if (!absoluteAddresses)
                {
                    client.BaseAddress = new Uri(settings.BaseUrl!);
                }

                // The SEC is told who is asking, with the contact it requires; without one no request is made (the source says not-configured before sending).
                client.DefaultRequestHeaders.UserAgent.TryParseAdd(source == MarketSources.Sec && options.Sec.IsConfigured ? options.Sec.UserAgent! : settings.UserAgent ?? options.UserAgent);
                // HttpClient.Timeout wraps the whole pipeline and would cut its own timeouts short.
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .RemoveAllLoggers()
            .RemoveAllResilienceHandlers()
            // The clients are used by long-lived services (the loader, the jobs): connections are recycled so DNS changes are followed. Yahoo replaces this handler with its cookie jar.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5), UseCookies = false });
        builder.AddResilienceHandler($"market-{source}", pipeline =>
        {
            pipeline.AddTimeout(TimeSpan.FromMinutes(3));
            var retry = new HttpRetryStrategyOptions { MaxRetryAttempts = 2, Delay = TimeSpan.FromSeconds(2), BackoffType = DelayBackoffType.Exponential, UseJitter = true };
            retry.DisableForUnsafeHttpMethods();
            pipeline.AddRetry(retry);
            pipeline.AddTimeout(TimeSpan.FromSeconds(60));
        });
        // Innermost (added after the pipeline): every attempt, retries included, waits for the rate limiter and is recorded.
        builder.AddHttpMessageHandler(sp => new MarketSourceHandler(source, sp.GetRequiredService<MarketRateLimiters>(), sp.GetRequiredService<IMarketSourceHealth>()));

        return builder;
    }
#pragma warning restore EXTEXP0001
}
