using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Reads the reports (INV-5 part B), one at a time with a forward-only reader, and turns each into the fiscal years it states: companies a stock is tied to first, the biggest first, then the rest by
/// their latest report. A company's reports are read oldest first, so each later report's figures supersede the earlier ones' with their own publication date and a comparative column that only repeats
/// what is stored adds nothing. A report is read once (a failed one waits <c>FailureBackoff</c> and is given up after <c>MaxAttempts</c>); the notes of a linked company's latest reports are stored as text.
/// Only companies with a report in the newest <c>ReportsPerCompany</c> are read: the older ones are the history of the rest.
/// </summary>
public sealed class EsefReportsPhase(IServiceScopeFactory scopes, IEuropeanFilingsSource source, IOptions<MarketOptions> options, TimeProvider clock, ILogger<EsefReportsPhase> logger)
{
    private const int MaxRefusalsInARow = 3;

    private static readonly string[] Refusals = ["rate-limited", "unauthorised", "network", "timeout", "source-unavailable"];

    private sealed record Work(Guid CompanyId, string Lei, bool Linked, List<ReportWork> Reports);

    private sealed record ReportWork(Guid Id, string ReportId, DateOnly PeriodEnd, DateTimeOffset AddedAt, DateTimeOffset? PublishedAt, string JsonUrl, string? ReportUrl, bool Unread, bool WithNotes);

    public async Task<PhaseResult> RunAsync(DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var esef = options.Value.Esef;
        var now = clock.GetUtcNow();
        List<Work> work;
        FxTable fx;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            fx = new FxTable(await db.FxRates.AsNoTracking().Where(r => r.RateDate >= DateOnly.FromDateTime(now.UtcDateTime).AddYears(-12)).ToListAsync(cancellationToken));
            work = await PlanAsync(db, esef, now, cancellationToken);
        }

        var refusalsInARow = 0;
        var (total, ok, failed, budget) = (work.Sum(w => w.Reports.Count(r => r.Unread)), 0, 0, esef.ReportsPerRun);
        var baseUrl = options.Value.Source(MarketSources.XbrlOrg).BaseUrl?.TrimEnd('/') ?? string.Empty;
        foreach (var company in work)
        {
            var map = ConceptMap.Ifrs.WithExtensions(EsefExtensionMap.Current.For(company.Lei));
            foreach (var report in company.Reports.Where(r => r.Unread).OrderBy(r => (r.PublishedAt ?? r.AddedAt, r.ReportId), KeyComparer))
            {
                if (clock.GetUtcNow() >= deadline)
                {
                    return new PhaseResult(total, ok, failed, "time-budget");
                }

                if (budget-- <= 0)
                {
                    return new PhaseResult(total, ok, failed, "reports-per-run");
                }

                try
                {
                    await ReadOneAsync(company, report, map, fx, baseUrl, cancellationToken);
                    ok++;
                    refusalsInARow = 0;
                }
                catch (MarketSourceException ex) when (Refusals.Contains(ex.Code))
                {
                    // A refusal of the whole source (rate limit, credentials) ends the phase and costs the report nothing. A network failure or timeout may be this report's own (a huge file that
                    // resets the connection), so it counts against it, and the phase ends only after a few in a row: otherwise the same first report would block every later one, every night.
                    if (ex.Code is "rate-limited" or "unauthorised" || ++refusalsInARow >= MaxRefusalsInARow)
                    {
                        return new PhaseResult(total, ok, failed, ex.Code);
                    }

                    failed++;
                    logger.EsefReportFailed(ex.Code);
                    await MarkFailedAsync(report.Id, ex.Code, cancellationToken);
                    continue;
                }
                catch (Exception ex) when (ex is MarketSourceException or DbUpdateException or InvalidOperationException)
                {
                    failed++;
                    var code = ex is MarketSourceException m ? m.Code : ex.GetType().Name;
                    logger.EsefReportFailed(code);
                    await MarkFailedAsync(report.Id, code, cancellationToken);
                }
            }
        }

        return new PhaseResult(total, ok, failed);
    }

    private static readonly IComparer<(DateTimeOffset, string)> KeyComparer = Comparer<(DateTimeOffset, string)>.Create((a, b) => a.Item1 != b.Item1 ? a.Item1.CompareTo(b.Item1) : string.CompareOrdinal(a.Item2, b.Item2));

    private static async Task<List<Work>> PlanAsync(MottainaiDbContext db, EsefOptions esef, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var companies = await db.OfficialCompanies.AsNoTracking().Where(c => c.Source == MarketSources.Esef && c.InUniverse).Select(c => new { c.Id, c.Identifier }).ToListAsync(cancellationToken);
        var reports = (await db.OfficialReports.AsNoTracking().Where(r => r.JsonUrl != null).Select(r => new { r.Id, r.CompanyId, r.ReportId, r.PeriodEnd, r.AddedAt, r.PublishedAt, r.JsonUrl, r.ReportUrl, r.ReadAt, r.Attempts, r.LastErrorCode, r.UpdatedAt }).ToListAsync(cancellationToken))
            .ToLookup(r => r.CompanyId);
        var caps = (await db.MarketInstruments.AsNoTracking().Where(i => i.IsActive && i.OfficialCompanyId != null).Select(i => new { Company = i.OfficialCompanyId!.Value, i.Id }).ToListAsync(cancellationToken))
            .GroupBy(i => i.Company).ToDictionary(g => g.Key, g => g.Select(i => i.Id).ToList());
        var cap = (await db.FundamentalSnapshots.AsNoTracking().Where(s => s.Source == MarketSources.YahooFundamentals && s.MarketCapEur != null).Select(s => new { s.InstrumentId, s.MarketCapEur }).ToListAsync(cancellationToken))
            .ToDictionary(s => s.InstrumentId, s => s.MarketCapEur!.Value);

        var filings = (await db.OfficialFilings.AsNoTracking().Where(f => f.Accession.StartsWith("esef:")).Select(f => new { f.CompanyId, f.Accession }).ToListAsync(cancellationToken)).Select(f => (f.CompanyId, f.Accession)).ToHashSet();
        var plan = new List<(Work Work, decimal? Cap, DateOnly Latest)>();
        foreach (var company in companies)
        {
            var window = reports[company.Id].OrderByDescending(r => r.PeriodEnd).ThenByDescending(r => r.AddedAt).Take(esef.ReportsPerCompany).ToList();
            var linked = caps.ContainsKey(company.Id);
            var notesFor = linked ? window.Take(esef.TextReportsPerCompany).Select(r => r.Id).ToHashSet() : [];
            var due = window.Where(r => r.ReadAt is null && r.Attempts < esef.MaxAttempts && (r.LastErrorCode is null || r.UpdatedAt <= now - esef.FailureBackoff)).Select(r => r.Id).ToHashSet();
            // A stock tied to the company after its reports were read still gets their text: the newest of them are read again for the notes (the figures they add are already stored).
            foreach (var r in window.Where(r => r.ReadAt is not null && notesFor.Contains(r.Id) && r.Attempts < esef.MaxAttempts && r.LastErrorCode is null && !filings.Contains((company.Id, "esef:" + r.ReportId))))
            {
                due.Add(r.Id);
            }

            if (due.Count == 0)
            {
                continue;
            }

            var biggest = linked ? caps[company.Id].Where(cap.ContainsKey).Select(id => (decimal?)cap[id]).Max() : null;
            plan.Add((new Work(company.Id, company.Identifier, linked, [.. window.Select(r => new ReportWork(r.Id, r.ReportId, r.PeriodEnd, r.AddedAt, r.PublishedAt, r.JsonUrl!, r.ReportUrl, due.Contains(r.Id), notesFor.Contains(r.Id)))]), biggest, window.Max(r => r.PeriodEnd)));
        }

        return [.. plan.OrderByDescending(p => p.Work.Linked).ThenByDescending(p => p.Cap ?? -1m).ThenByDescending(p => p.Latest).ThenBy(p => p.Work.Lei, StringComparer.Ordinal).Select(p => p.Work)];
    }

    private async Task ReadOneAsync(Work company, ReportWork report, ConceptMap map, FxTable fx, string baseUrl, CancellationToken cancellationToken)
    {
        var filed = DateOnly.FromDateTime((report.PublishedAt ?? report.AddedAt).UtcDateTime);
        var reference = new EsefReportRef(report.ReportId, filed, report.PublishedAt is null ? "date-added" : "published");
        var read = await source.ReadReportAsync(report.JsonUrl, map, reference, report.WithNotes, cancellationToken);

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var now = clock.GetUtcNow();
        var row = await db.OfficialReports.FirstAsync(r => r.Id == report.Id, cancellationToken);
        row.Attempts++;
        row.UpdatedAt = now;
        if (read is null)
        {
            // The register no longer has the file: given up on, not retried every night.
            (row.LastErrorCode, row.Attempts) = ("not-found", options.Value.Esef.MaxAttempts);
            await db.SaveChangesAsync(cancellationToken);

            return;
        }

        var entity = await db.OfficialCompanies.FirstAsync(c => c.Id == company.CompanyId, cancellationToken);
        var notesStored = 0;
        var accounts = OfficialYearsBuilder.Build(read.Facts, map, fx);
        await OfficialAccountsStore.ApplyAsync(db, entity, MarketSources.Esef, accounts, now, cancellationToken);
        if (report.WithNotes)
        {
            notesStored = await EsefTextStore.ApplyAsync(db, entity, reference, report.PeriodEnd, EsefUrls.OrNull(report.ReportUrl) is { } url ? $"{baseUrl}{url}" : baseUrl, read, now, cancellationToken);
        }

        (entity.FactsFetchedAt, entity.LastAttemptAt, entity.UpdatedAt, entity.LastErrorCode) = (now, now, now, null);
        // An older report read late (a retry, or one the index listed later) must not move the company's size or its "filed through" date back.
        if (accounts.Versions.Count > 0 && accounts.Versions.Max(v => v.FiledOn) is var newest && (entity.FactsFiledThrough is null || newest >= entity.FactsFiledThrough))
        {
            entity.FactsFiledThrough = newest;
            OfficialSize.Set(entity, accounts, fx);
        }

        // "no-notes" says the notes were asked for and the report had none to keep, so a company tied to a stock later is not read again for nothing.
        (row.ReadAt, row.LastErrorCode) = (now, accounts.Versions.Count == 0 ? "no-facts" : report.WithNotes && notesStored == 0 ? "no-notes" : null);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Another replica stored the same report first: what it wrote is the same.
        }
    }

    private async Task MarkFailedAsync(Guid reportRowId, string code, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var row = await db.OfficialReports.FirstOrDefaultAsync(r => r.Id == reportRowId, cancellationToken);
        if (row is null)
        {
            return;
        }

        (row.Attempts, row.LastErrorCode, row.UpdatedAt) = (row.Attempts + 1, code.Length > 40 ? code[..40] : code, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }
}
