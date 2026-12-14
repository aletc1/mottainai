namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// What changed in a list since the previous run: who <c>Entered</c> (new rank), who <c>Exited</c> (previous rank, the new rank or the stage it stopped at, and why) and who <c>Moved</c> (from, to). The same
/// function gives the stored movements of the global and regional lists and the ones computed when a sector, an industry or an index is asked for.
/// </summary>
public static class FocusMovements
{
    /// <param name="previous">The list of the same scope in the previous run; null for the first run, when everything is an entry.</param>
    /// <param name="current">The list of this run.</param>
    /// <param name="companies">This run's evaluations by instrument (to say why a company left).</param>
    /// <param name="p">The parameters of the run (the focus size, to tell a company the sector cap pushed out from one whose score fell).</param>
    /// <param name="paramsChanged">The parameters differ from the previous run's: every movement carries <see cref="FocusReason.Params"/>.</param>
    public static IReadOnlyList<FocusMovement> Compare(FocusList? previous, FocusList current, IReadOnlyDictionary<Guid, FocusCompany> companies, bool paramsChanged, FunnelParameters p)
    {
        var before = previous?.Items.ToDictionary(i => i.InstrumentId, i => i.ScopeRank) ?? [];
        var after = current.Items.ToDictionary(i => i.InstrumentId, i => i.ScopeRank);
        var result = new List<FocusMovement>();

        foreach (var item in current.Items.OrderBy(i => i.ScopeRank))
        {
            if (!before.TryGetValue(item.InstrumentId, out var was))
            {
                result.Add(Make(new FocusMovement(item.InstrumentId, FocusChange.Entered, null, item.ScopeRank, 5, FocusReason.Score, null), paramsChanged));
            }
            else if (was != item.ScopeRank)
            {
                result.Add(Make(new FocusMovement(item.InstrumentId, FocusChange.Moved, was, item.ScopeRank, 5, FocusReason.Score, null), paramsChanged));
            }
        }

        foreach (var (id, was) in before.OrderBy(b => b.Value))
        {
            if (after.ContainsKey(id))
            {
                continue;
            }

            result.Add(Make(Exit(id, was, current, companies, p), paramsChanged));
        }

        return result;
    }

    private static FocusMovement Exit(Guid id, int was, FocusList current, IReadOnlyDictionary<Guid, FocusCompany> companies, FunnelParameters p)
    {
        if (!companies.TryGetValue(id, out var company))
        {
            // Not evaluated at all this run (it left the catalogue): there is no rule to name.
            return new FocusMovement(id, FocusChange.Exited, was, null, null, FocusReason.Data, "not-evaluated");
        }

        if (company.GlobalRank is null)
        {
            var reason = company.Reason == FunnelReason.Filter ? FocusReason.Filter : FocusReason.Data;

            return new FocusMovement(id, FocusChange.Exited, was, null, company.Stage, reason, company.FailedRule);
        }

        current.Ranks.TryGetValue(id, out var rank);
        var newRank = rank == 0 ? (int?)null : rank;
        // Still ranked in the scope without the cap: within the size the cap pushed it out, beyond it the score fell (no detail); not ranked there at all means it left the scope.
        var inScope = current.UncappedRanks.TryGetValue(id, out var uncapped);
        var detail = newRank is not null ? null : !inScope ? "left-scope" : uncapped <= p.FocusSize ? "sector-cap" : null;

        return new FocusMovement(id, FocusChange.Exited, was, newRank, company.Stage, FocusReason.Score, detail);
    }

    private static FocusMovement Make(FocusMovement movement, bool paramsChanged) =>
        paramsChanged ? movement with { Reason = FocusReason.Params, Detail = Original(movement) } : movement;

    private static string? Original(FocusMovement m) =>
        m.Detail is not null ? $"{m.Reason.ToString().ToLowerInvariant()}:{m.Detail}" : m.Reason.ToString().ToLowerInvariant();
}
