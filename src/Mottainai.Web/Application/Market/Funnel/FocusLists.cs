namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// The lists of the focus, all taken from the one global rank with nothing recomputed: a scope picks the companies, keeps the order of the global rank and numbers them again. The global list is the
/// only one with the cap on companies of one sector (<c>MaxPerSectorGlobal</c>), so it is not one or two sectors; the others are uncapped.
/// </summary>
public static class FocusLists
{
    /// <param name="companies">Every evaluation of the run.</param>
    /// <param name="scope">The slice to list.</param>
    /// <param name="p">The parameters of the run (the focus size and the cap per sector).</param>
    /// <param name="indexMembers">The companies of the index when the scope is one (null otherwise).</param>
    public static FocusList Build(IReadOnlyCollection<FocusCompany> companies, FocusScope scope, FunnelParameters p, IReadOnlySet<Guid>? indexMembers = null)
    {
        var inScope = companies
            .Where(c => c.GlobalRank is not null && Matches(c, scope, indexMembers))
            .OrderBy(c => c.GlobalRank!.Value)
            .ThenBy(c => c.Key, StringComparer.Ordinal)
            .ToList();

        var uncapped = new Dictionary<Guid, int>();
        for (var i = 0; i < inScope.Count; i++)
        {
            uncapped[inScope[i].InstrumentId] = i + 1;
        }

        var kept = new List<FocusCompany>();
        var perSector = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var company in inScope)
        {
            if (scope.IsGlobal && p.MaxPerSectorGlobal > 0)
            {
                var sector = company.SectorKey ?? string.Empty;
                var count = perSector.GetValueOrDefault(sector);
                if (count >= p.MaxPerSectorGlobal)
                {
                    continue;
                }

                perSector[sector] = count + 1;
            }

            kept.Add(company);
        }

        var ranks = new Dictionary<Guid, int>();
        for (var i = 0; i < kept.Count; i++)
        {
            ranks[kept[i].InstrumentId] = i + 1;
        }

        var items = kept.Take(p.FocusSize).Select((c, i) => new FocusItem(c.InstrumentId, i + 1, c.GlobalRank!.Value)).ToList();

        return new FocusList(items, ranks, uncapped);
    }

    public static bool Matches(FocusCompany c, FocusScope scope, IReadOnlySet<Guid>? indexMembers = null) =>
        (scope.Region is null || c.Region == scope.Region)
        && (scope.Sector is null || c.SectorKey == scope.Sector)
        && (scope.Industry is null || c.IndustryKey == scope.Industry)
        && (scope.Index is null || (indexMembers?.Contains(c.InstrumentId) ?? false));
}
