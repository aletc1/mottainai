using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Commands.Market.Funnel;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>What the read side of the funnel shares: finding a run, reading the lists of one, the stored or computed movements, and a company's standing over the runs. Global data: nothing here opens a tenant scope.</summary>
public static class FunnelReader
{
    /// <summary>The run asked for, or the latest; null when there is none (or not that one).</summary>
    public static async Task<MarketFunnelRun?> ResolveRunAsync(IAppDbContext db, Guid? run, CancellationToken cancellationToken) =>
        run is { } id
            ? await db.FunnelRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            : await db.FunnelRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).FirstOrDefaultAsync(cancellationToken);

    public static FunnelRunInfoDto Info(MarketFunnelRun run) => new(run.Id, run.AsOf, run.ParamsVersion, run.ParamsHash);

    /// <summary>How old the data behind a run was in each region, the regions it ranks (the stored list, or US and Europe when it was empty) and the parameters a sentence quotes.</summary>
    public static FunnelRunDataDto Data(MarketFunnelRun run)
    {
        var p = ParametersOf(run);

        return new FunnelRunDataDto(
            FunnelJson.Read<SortedDictionary<string, RegionAsOf>>(run.FundamentalsAsOf) ?? [],
            FunnelJson.Read<SortedDictionary<string, RegionAsOf>>(run.PricesAsOf) ?? [],
            [.. p.RankedRegions.Select(r => r.ToString())],
            new FunnelQuotedParametersDto(
                p.MinMarketCapEur, p.MinYears, p.MaxPriceAgeDays, p.MaxAccountsAgeMonths, p.FcfWindow, p.FcfPositiveYears, p.MaxNetDebtToEbitda, p.MaxShareGrowth,
                p.ShareGrowthYears, p.MinPeers, p.FocusSize, p.MaxPerSectorGlobal, p.DiscountRate, p.ValuationYears, p.MinEpsYears));
    }

    public static FunnelParameters ParametersOf(MarketFunnelRun run) => FunnelJson.Read<FunnelParameters>(run.Params) ?? new FunnelParameters();

    /// <summary>Every evaluation of a run reduced to what a list needs, with the instrument's key.</summary>
    public static async Task<List<FocusCompany>> CompaniesAsync(IAppDbContext db, Guid runId, CancellationToken cancellationToken)
    {
        var rows = await (from e in db.FunnelEvaluations.AsNoTracking().Where(e => e.RunId == runId)
                          join i in db.MarketInstruments.AsNoTracking() on e.InstrumentId equals i.Id
                          select new { Row = e, i.Key }).ToListAsync(cancellationToken);

        return [.. rows.Select(r => FunnelRows.ToFocusCompany(r.Row, r.Key))];
    }

    /// <summary>The companies of an index scope (null for the others): what <c>index_memberships</c> holds, which may be nothing.</summary>
    public static async Task<HashSet<Guid>?> IndexMembersAsync(IAppDbContext db, FocusScope scope, CancellationToken cancellationToken) =>
        scope.Index is null ? null : (await db.IndexMemberships.AsNoTracking().Where(m => m.IndexKey == scope.Index).Select(m => m.InstrumentId).ToListAsync(cancellationToken)).ToHashSet();

    public static async Task<MarketFunnelRun?> PreviousAsync(IAppDbContext db, MarketFunnelRun run, CancellationToken cancellationToken) =>
        run.PreviousRunId is { } id ? await db.FunnelRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken) : null;

    /// <summary>The movements of a scope in a run: read from the rows for the global and regional lists, computed from the two runs for the others.</summary>
    public static async Task<IReadOnlyList<FocusMovement>> MovementsAsync(IAppDbContext db, MarketFunnelRun run, FocusScope scope, CancellationToken cancellationToken)
    {
        if (scope.IsStored)
        {
            var rows = await db.FocusChanges.AsNoTracking().Where(c => c.RunId == run.Id && c.Scope == scope.Text).ToListAsync(cancellationToken);

            return [.. rows.Select(r => new FocusMovement(
                r.InstrumentId,
                Enum.Parse<FocusChange>(r.Change),
                r.PreviousRank,
                r.NewRank,
                r.NewStage,
                Enum.Parse<FocusReason>(r.Reason),
                r.ReasonDetail)).OrderBy(m => m.NewRank ?? int.MaxValue).ThenBy(m => m.PreviousRank ?? int.MaxValue)];
        }

        var p = ParametersOf(run);
        var members = await IndexMembersAsync(db, scope, cancellationToken);
        var current = await CompaniesAsync(db, run.Id, cancellationToken);
        var previous = await PreviousAsync(db, run, cancellationToken);
        var before = previous is null ? null : FocusLists.Build(await CompaniesAsync(db, previous.Id, cancellationToken), scope, ParametersOf(previous), members);

        return FocusMovements.Compare(before, FocusLists.Build(current, scope, p, members), current.ToDictionary(c => c.InstrumentId), previous is not null && previous.ParamsHash != run.ParamsHash, p);
    }

    /// <summary>The standing of companies in the global list and in a region's, at a run, from the stored movements of the runs up to it.</summary>
    public static async Task<Dictionary<Guid, (FocusStandingDto Global, FocusStandingDto? Region)>> StandingsAsync(
        IAppDbContext db, MarketFunnelRun run, IReadOnlyCollection<(Guid Id, string? Region)> companies, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, (FocusStandingDto, FocusStandingDto?)>();
        if (companies.Count == 0)
        {
            return result;
        }

        // The ordinal of a run is its place among the published runs: the standing counts runs, not days.
        var runs = await db.FunnelRuns.AsNoTracking().OrderBy(r => r.AsOf).ThenBy(r => r.Id).Select(r => new { r.Id, r.AsOf }).ToListAsync(cancellationToken);
        var ordinal = runs.Select((r, i) => (r.Id, r.AsOf, Ordinal: i + 1)).ToDictionary(r => r.Id);
        var current = ordinal[run.Id].Ordinal;
        var ids = companies.Select(c => c.Id).ToList();
        var scopes = new List<string> { FocusScope.Global };
        scopes.AddRange(companies.Where(c => c.Region is not null).Select(c => "region:" + c.Region).Distinct());
        var changes = await db.FocusChanges.AsNoTracking().Where(c => ids.Contains(c.InstrumentId) && scopes.Contains(c.Scope)).Select(c => new { c.InstrumentId, c.Scope, c.RunId, c.Change }).ToListAsync(cancellationToken);

        FocusStandingDto Standing(Guid id, string scope)
        {
            var events = changes.Where(c => c.InstrumentId == id && c.Scope == scope && ordinal.ContainsKey(c.RunId))
                .Select(c => (ordinal[c.RunId].Ordinal, ordinal[c.RunId].AsOf, Enum.Parse<FocusChange>(c.Change)));
            var s = FocusHistory.At(events, current);

            return new FocusStandingDto(s.InFocus, s.Since, s.ConsecutiveRuns, s.TimesEntered);
        }

        foreach (var (id, region) in companies)
        {
            result[id] = (Standing(id, FocusScope.Global), region is null ? null : Standing(id, "region:" + region));
        }

        return result;
    }
}
