using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>The row that says what the bulk source has done (<c>official_source_state</c>), created on first use.</summary>
public static class SecStates
{
    public static async Task<OfficialSourceState> LoadAsync(MottainaiDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var state = await db.OfficialSourceStates.FirstOrDefaultAsync(s => s.Source == MarketSources.Sec, cancellationToken);
        if (state is null)
        {
            state = new OfficialSourceState { Source = MarketSources.Sec, UpdatedAt = now };
            db.OfficialSourceStates.Add(state);
        }

        return state;
    }

    /// <summary>A bulk pass has begun and has not finished: the next run resumes it.</summary>
    public static bool BulkInProgress(OfficialSourceState state) => state.BulkStartedAt is { } started && (state.BulkReadAt is null || started > state.BulkReadAt);

    public static bool BulkDue(OfficialSourceState state, DateTimeOffset now, TimeSpan reconcileEvery) =>
        BulkInProgress(state) || state.BulkReadAt is null || now - state.BulkReadAt > reconcileEvery;
}
