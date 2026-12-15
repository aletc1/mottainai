using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Commands.Investment;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Investment;

/// <summary>
/// The small mark "the family has an analysis of this asset, saved on that date" for a page of a list (the explorer, "En el foco"). It reads <c>instrument_analyses</c>, which is family data: it needs a tenant scope, takes
/// the latest live version of each asset and filters the soft delete explicitly (never a second global filter). The only place that builds the mark, so a list and a search say the same.
/// </summary>
public static class AnalysisMarks
{
    public static async Task<Dictionary<Guid, AnalysisMarkDto>> LoadAsync(IAppDbContext db, TimeProvider clock, IReadOnlyCollection<(Guid Id, AssetClass Class)> instruments, CancellationToken cancellationToken)
    {
        var ids = instruments.Select(i => i.Id).ToList();
        var latest = await db.InstrumentAnalyses.AsNoTracking()
            .Where(a => ids.Contains(a.InstrumentId) && a.DeletedAt == null && a.Version == db.InstrumentAnalyses.Where(x => x.InstrumentId == a.InstrumentId && x.DeletedAt == null).Max(x => x.Version))
            .Select(a => new { a.InstrumentId, a.CreatedAt, a.AssetClass })
            .ToListAsync(cancellationToken);
        if (latest.Count == 0)
        {
            return [];
        }

        var zone = await AnalysisFreshness.ZoneAsync(db, cancellationToken);
        var now = clock.GetUtcNow();
        var classes = instruments.ToDictionary(i => i.Id, i => i.Class);

        return latest.ToDictionary(
            a => a.InstrumentId,
            a => new AnalysisMarkDto(a.CreatedAt, AnalysisFreshness.OutOfDateReason(a.CreatedAt, a.AssetClass, classes[a.InstrumentId], zone, now) is not null));
    }
}
