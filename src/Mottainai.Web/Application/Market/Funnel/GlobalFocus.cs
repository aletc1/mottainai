using Microsoft.Extensions.Caching.Memory;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>The companies in the global list of a run and their place in it: what "in focus this week" means in the explorer. Not <c>global_rank &lt;= 30</c>: the list takes at most a few companies of a sector, so it is built with the same code as the page of the list.</summary>
public sealed record GlobalFocus(Guid RunId, IReadOnlyDictionary<Guid, int> Ranks)
{
    private static readonly TimeSpan Keep = TimeSpan.FromHours(1);

    // The cache is shared with the rest of the application: a prefix keeps a bare run id from ever meeting another entry.
    private static string CacheKey(Guid runId) => "focus:global:" + runId;

    /// <summary>The latest run's global list, or null before the first run. A run is an immutable snapshot, so the list is cached by its id (the latest run is one cheap query).</summary>
    public static async Task<GlobalFocus?> LatestAsync(IAppDbContext db, IMemoryCache cache, CancellationToken cancellationToken)
    {
        var run = await FunnelReader.ResolveRunAsync(db, null, cancellationToken);
        if (run is null)
        {
            return null;
        }

        var key = CacheKey(run.Id);
        if (cache.TryGetValue(key, out GlobalFocus? known) && known is not null)
        {
            return known;
        }

        var companies = await FunnelReader.CompaniesAsync(db, run.Id, cancellationToken);
        var list = FocusLists.Build(companies, FocusScope.ForGlobal, FunnelReader.ParametersOf(run));
        var focus = new GlobalFocus(run.Id, list.Items.ToDictionary(i => i.InstrumentId, i => i.ScopeRank));
        cache.Set(key, focus, Keep);

        return focus;
    }
}
