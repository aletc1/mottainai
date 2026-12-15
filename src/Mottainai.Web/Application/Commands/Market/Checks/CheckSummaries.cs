using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market.Checks;

namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>The counts of the stored checks of a page of stocks, one query over their ids: what a list shows next to a name. A stock with no stored checks has none here.</summary>
public static class CheckSummaries
{
    public static async Task<Dictionary<Guid, CheckSummaryDto>> LoadAsync(IAppDbContext db, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var list = ids.ToList();
        var rows = await db.InstrumentChecks.AsNoTracking().Where(c => list.Contains(c.InstrumentId)).Select(c => new { c.InstrumentId, c.CheckKey, c.Level }).ToListAsync(cancellationToken);

        return rows.GroupBy(r => r.InstrumentId).ToDictionary(
            g => g.Key,
            g => CheckMapper.Summary(CheckSummary.Of(g.Select(r => (r.CheckKey, Enum.Parse<CheckLevel>(r.Level))))));
    }

    /// <summary>The keys of the checks that answer "can it handle its debt?": the ones a "no debt alerts" filter looks at.</summary>
    public static readonly IReadOnlyList<string> DebtKeys = [CheckKeys.NetDebtEbitda, CheckKeys.InterestCoverage, CheckKeys.Dilution, CheckKeys.Payout];

    public static readonly string AlertLevel = CheckLevel.Alert.ToString();
}
