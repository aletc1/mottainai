using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Commands.Market.Checks;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Checks;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class GetChecksAdminHandler(IAppDbContext db, ICheckSettings settings) : IRequestHandler<GetChecksAdmin, ValueTask<Result<ChecksAdminDto>>>
{
    private static readonly string NoData = CheckLevel.NoData.ToString();

    public async ValueTask<Result<ChecksAdminDto>> Handle(GetChecksAdmin request, CancellationToken cancellationToken)
    {
        var p = settings.Parameters;
        var runs = await db.CheckRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).Take(GetChecksAdmin.Runs).ToListAsync(cancellationToken);
        var references = await db.CheckReferenceRates.AsNoTracking().OrderByDescending(r => r.SetAt).ThenByDescending(r => r.Id).Take(6).ToListAsync(cancellationToken);

        // What is stored now (the nightly rows and the on-demand ones), not what the last run counted.
        var counts = await (from c in db.InstrumentChecks.AsNoTracking()
                            join i in db.MarketInstruments.AsNoTracking() on c.InstrumentId equals i.Id
                            group c by new { c.CheckKey, i.Region, c.Level } into g
                            select new { g.Key.CheckKey, g.Key.Region, g.Key.Level, Count = g.Count() }).ToListAsync(cancellationToken);
        var reasons = await db.InstrumentChecks.AsNoTracking().Where(c => c.Level == NoData && c.Reason != null)
            .GroupBy(c => new { c.CheckKey, c.Reason }).Select(g => new { g.Key.CheckKey, Reason = g.Key.Reason!, Count = g.Count() }).ToListAsync(cancellationToken);
        var affected = await (from c in db.InstrumentChecks.AsNoTracking().Where(c => c.Level == NoData)
                              group c by c.InstrumentId into g
                              orderby g.Count() descending, g.Key
                              select new { Id = g.Key, Count = g.Count() }).Take(GetChecksAdmin.MostAffectedStocks).ToListAsync(cancellationToken);
        var affectedIds = affected.Select(a => a.Id).ToList();
        var names = await db.MarketInstruments.AsNoTracking().Where(i => affectedIds.Contains(i.Id)).Select(i => new { i.Id, i.Key, i.Name, i.Region }).ToDictionaryAsync(i => i.Id, cancellationToken);
        var keys = (await db.InstrumentChecks.AsNoTracking().Where(c => c.Level == NoData && affectedIds.Contains(c.InstrumentId)).Select(c => new { c.InstrumentId, c.CheckKey }).ToListAsync(cancellationToken))
            .GroupBy(c => c.InstrumentId).ToDictionary(g => g.Key, g => g.Select(c => c.CheckKey).Order(StringComparer.Ordinal).ToList());

        var latest = runs.FirstOrDefault();

        return Result.Ok(new ChecksAdminDto(
            p,
            p.Hash(),
            latest?.ParamsVersion,
            latest is not null && latest.ParamsHash != p.Hash(),
            references.Count == 0 ? null : Reference(references[0]),
            [.. references.Skip(1).Select(Reference)],
            [.. runs.Select(r => new ChecksAdminRunDto(r.Id, r.AsOf, r.ParamsVersion, r.Evaluated, r.Changed, r.DurationMs, r.FunnelRunId))],
            [.. counts.OrderBy(c => CheckKeys.All.ToList().IndexOf(c.CheckKey)).ThenBy(c => c.Region).ThenBy(c => c.Level, StringComparer.Ordinal).Select(c => new ChecksAdminCountDto(c.CheckKey, c.Region?.ToString(), c.Level, c.Count))],
            [.. reasons.OrderBy(r => CheckKeys.All.ToList().IndexOf(r.CheckKey)).ThenByDescending(r => r.Count).ThenBy(r => r.Reason, StringComparer.Ordinal).Select(r => new ChecksAdminReasonDto(r.CheckKey, r.Reason, r.Count))],
            [.. affected.Where(a => names.ContainsKey(a.Id)).Select(a => new ChecksAdminAffectedDto(names[a.Id].Key, names[a.Id].Name, names[a.Id].Region?.ToString(), a.Count, keys.GetValueOrDefault(a.Id) ?? []))]));
    }

    private static CheckReferenceDto Reference(Domain.Market.MarketCheckReferenceRate r) => new(r.Rate, r.Label, r.AsOf);
}
