using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

public static class MarketRefreshServiceCollectionExtensions
{
    /// <summary>
    /// The refresh engine: the calendar and planner from <c>Market:*</c>, the jobs, the on-demand loader, the processor, and (each behind its own switch) the scheduler and the worker. It needs the sources
    /// (<c>AddMarketSources</c>) and the database. Split from the sources so tests can swap the sources for fakes.
    /// </summary>
    public static IServiceCollection AddMarketRefresh(this IServiceCollection services, bool schedulerEnabled, bool workerEnabled)
    {
        services.AddSingleton(sp => new ExchangeCalendar(sp.GetRequiredService<IOptions<MarketOptions>>().Value.Schedules()));
        services.AddSingleton(sp =>
        {
            var market = sp.GetRequiredService<IOptions<MarketOptions>>().Value;

            return MarketWindowPlanner.Default(sp.GetRequiredService<ExchangeCalendar>(), market.EodDelay, market.CatchUp);
        });
        services.AddSingleton(sp => new TradingCalendar(sp.GetRequiredService<IOptions<MarketOptions>>().Value.TradingSessions()));
        services.AddSingleton<MarketRefreshSignal>();
        services.AddSingleton<MarketRefreshService>();
        services.AddSingleton<MarketHealthStore>();
        services.AddSingleton<MarketRefreshProcessor>();
        services.AddSingleton<InstrumentDataLoader>();
        services.AddSingleton<IInstrumentDataLoader>(sp => sp.GetRequiredService<InstrumentDataLoader>());
        services.AddSingleton<IMarketRefreshTrigger>(sp => sp.GetRequiredService<MarketRefreshService>());

        services.AddSingleton<IMarketRefreshJob, CatalogueJob>();
        services.AddSingleton<IMarketRefreshJob>(sp => ActivatorUtilities.CreateInstance<EndOfDayJob>(sp, MarketRunKind.EndOfDay));
        services.AddSingleton<IMarketRefreshJob>(sp => ActivatorUtilities.CreateInstance<EndOfDayJob>(sp, MarketRunKind.Crypto));
        services.AddSingleton<IMarketRefreshJob, FxJob>();
        services.AddSingleton<IMarketRefreshJob, WarmupJob>();
        services.AddSingleton<HomeSymbolPhase>();
        services.AddSingleton<IMarketRefreshJob, FundamentalsJob>();
        services.AddSingleton<IMarketRefreshJob, GleifJob>();
        services.AddSingleton<IMarketRefreshJob, FunnelJob>();
        services.AddSingleton<IMarketRefreshJob, CheckJob>();
        services.AddSingleton<ICheckRecomputer, CheckRecomputer>();
        services.AddSingleton<SecUniversePhase>();
        services.AddSingleton<SecFactsPhase>();
        services.AddSingleton<SecLinkPhase>();
        services.AddSingleton<SecTextPhase>();
        services.AddSingleton<IMarketRefreshJob, SecJob>();
        services.AddSingleton<EsefIndexPhase>();
        services.AddSingleton<EsefLinkPhase>();
        services.AddSingleton<EsefReportsPhase>();
        services.AddSingleton<IMarketRefreshJob, EsefJob>();
        services.AddSingleton<IMarketRefreshJob, WikidataJob>();

        if (schedulerEnabled)
        {
            services.AddHostedService<MarketScheduler>();
        }

        if (workerEnabled)
        {
            services.AddHostedService<MarketRefreshWorker>();
        }

        return services;
    }
}
