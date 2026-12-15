using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>The row that says what an official source has done (<c>official_source_state</c>; the SEC's by default, the ESEF register's by name), created on first use.</summary>
public static class SecStates
{
    public static async Task<OfficialSourceState> LoadAsync(MottainaiDbContext db, DateTimeOffset now, CancellationToken cancellationToken, string source = MarketSources.Sec)
    {
        var state = await db.OfficialSourceStates.FirstOrDefaultAsync(s => s.Source == source, cancellationToken);
        if (state is null)
        {
            state = new OfficialSourceState { Source = source, UpdatedAt = now };
            db.OfficialSourceStates.Add(state);
        }

        return state;
    }

    /// <summary>A bulk pass has begun and has not finished: the next run resumes it.</summary>
    public static bool BulkInProgress(OfficialSourceState state) => state.BulkStartedAt is { } started && (state.BulkReadAt is null || started > state.BulkReadAt);

    public static bool BulkDue(OfficialSourceState state, DateTimeOffset now, TimeSpan reconcileEvery) =>
        BulkInProgress(state) || state.BulkReadAt is null || now - state.BulkReadAt > reconcileEvery;
}
