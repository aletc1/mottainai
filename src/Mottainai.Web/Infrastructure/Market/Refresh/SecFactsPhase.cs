using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The facts of the companies in the universe (INV-5). When no bulk pass has run in <c>ReconcileEvery</c> (the first night, then once a quarter) the whole bulk file is read by ranges, one company at
/// a time, skipping the ones a pass in progress already read, so a night the time budget cuts short resumes the next. Otherwise the week's pass: the daily index of the days up to a week ago names
/// who filed an annual report, and only those companies are asked for again (with their own record). A company in the universe that was never read is read too, whichever pass it is.
/// </summary>
public sealed class SecFactsPhase(IServiceScopeFactory scopes, ISecFilingsSource source, IOptions<MarketOptions> options, TimeProvider clock, ILogger<SecFactsPhase> logger)
{
    private const int MaxConsecutiveFailures = 15;

    public async Task<PhaseResult> RunAsync(DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var sec = options.Value.Sec;
        var now = clock.GetUtcNow();
        FxTable fx;
        OfficialSourceState state;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            // The facts wait for every company's record: the universe is not known before.
            if (await db.OfficialCompanies.AnyAsync(c => c.Source == MarketSources.Sec && c.ProfileAt == null, cancellationToken))
            {
                return new PhaseResult(0, 0, 0, "waiting-for-profiles");
            }

            fx = new FxTable(await db.FxRates.AsNoTracking().Where(r => r.RateDate >= DateOnly.FromDateTime(now.UtcDateTime).AddYears(-12)).ToListAsync(cancellationToken));
            state = await SecStates.LoadAsync(db, now, cancellationToken);
            state = new OfficialSourceState { Source = state.Source, BulkReadAt = state.BulkReadAt, BulkStartedAt = state.BulkStartedAt, IndexThrough = state.IndexThrough, TickersAt = state.TickersAt, UpdatedAt = state.UpdatedAt };
        }

        try
        {
            return SecStates.BulkDue(state, now, sec.ReconcileEvery) ? await BulkAsync(state, fx, deadline, cancellationToken) : await WeeklyAsync(state, fx, deadline, cancellationToken);
        }
        catch (MarketSourceException ex)
        {
            return new PhaseResult(0, 0, 0, ex.Code);
        }
    }

    private async Task<PhaseResult> BulkAsync(OfficialSourceState state, FxTable fx, DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var startedAt = SecStates.BulkInProgress(state) ? state.BulkStartedAt!.Value : now;
        await SaveStateAsync(s => s.BulkStartedAt = startedAt, cancellationToken);

        Dictionary<string, (Guid Id, DateTimeOffset? FetchedAt)> universe;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            universe = await db.OfficialCompanies.AsNoTracking().Where(c => c.Source == MarketSources.Sec && c.InUniverse).Select(c => new { c.Identifier, c.Id, c.FactsFetchedAt })
                .ToDictionaryAsync(c => c.Identifier, c => (c.Id, c.FactsFetchedAt), StringComparer.Ordinal, cancellationToken);
        }

        var (total, ok, failed, consecutive) = (universe.Count(c => c.Value.FetchedAt is null || c.Value.FetchedAt < startedAt), 0, 0, 0);
        var stoppedBy = (string?)null;
        var completed = await source.ReadBulkCompanyFactsAsync(
            ConceptMap.UsGaap,
            cik => universe.TryGetValue(cik, out var company) && (company.FetchedAt is null || company.FetchedAt < startedAt),
            async (cik, facts) =>
            {
                if (clock.GetUtcNow() >= deadline)
                {
                    stoppedBy = "time-budget";

                    return false;
                }

                try
                {
                    await StoreAsync(universe[cik].Id, facts, fx, cancellationToken);
                    (ok, consecutive) = (ok + 1, 0);
                }
                catch (Exception ex) when (ex is MarketSourceException or DbUpdateException or InvalidOperationException)
                {
                    failed++;
                    if (++consecutive >= MaxConsecutiveFailures)
                    {
                        stoppedBy = "too-many-failures";

                        return false;
                    }
                }

                return true;
            },
            cancellationToken);

        if (completed)
        {
            await SaveStateAsync(s =>
            {
                s.BulkReadAt = clock.GetUtcNow();
                // The file reflects the filings up to the night it was made: the week's passes continue from the days around the start of this one.
                s.IndexThrough = DateOnly.FromDateTime(startedAt.UtcDateTime).AddDays(-2);
            }, cancellationToken);
        }

        return new PhaseResult(total, ok, failed, completed ? null : stoppedBy ?? "interrupted");
    }

    private async Task<PhaseResult> WeeklyAsync(OfficialSourceState state, FxTable fx, DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var sec = options.Value.Sec;
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var to = today.AddDays(-sec.IndexLagDays);
        var from = (state.IndexThrough ?? today.AddDays(-21)).AddDays(1);
        var filers = new HashSet<string>(StringComparer.Ordinal);
        var last = state.IndexThrough;
        var days = 0;
        for (var day = from; day <= to && days < sec.IndexDaysPerRun; day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                last = day;
                continue;
            }

            if (clock.GetUtcNow() >= deadline)
            {
                break;
            }

            var index = await source.GetDailyIndexAsync(day, cancellationToken);
            days++;
            last = day;
            foreach (var entry in index ?? [])
            {
                if (OfficialYearsBuilder.IsAnnualForm(entry.Form))
                {
                    filers.Add(entry.Cik);
                }
            }
        }

        List<(Guid Id, string Cik)> targets;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var ciks = filers.ToList();
            targets = [.. (await db.OfficialCompanies.AsNoTracking().Where(c => c.Source == MarketSources.Sec && c.InUniverse && (c.FactsFetchedAt == null || ciks.Contains(c.Identifier)))
                .OrderBy(c => c.FactsFetchedAt == null ? 0 : 1).ThenBy(c => c.Identifier).Take(sec.CompaniesPerRun).Select(c => new { c.Id, c.Identifier }).ToListAsync(cancellationToken)).Select(c => (c.Id, c.Identifier))];
        }

        var (ok, failed, consecutive) = (0, 0, 0);
        string? stoppedBy = null;
        foreach (var (id, cik) in targets)
        {
            if (clock.GetUtcNow() >= deadline)
            {
                stoppedBy = "time-budget";
                break;
            }

            try
            {
                var facts = await source.GetCompanyFactsAsync(cik, ConceptMap.UsGaap, cancellationToken);
                var submission = await source.GetSubmissionAsync(cik, cancellationToken);
                await StoreAsync(id, facts ?? CompanyFacts.Empty, fx, cancellationToken, submission, facts is null);
                (ok, consecutive) = (ok + 1, 0);
            }
            catch (MarketSourceException ex) when (ex.Code is "rate-limited" or "unauthorised" or "network" or "timeout" or "not-configured")
            {
                stoppedBy = ex.Code;
                break;
            }
            catch (Exception ex) when (ex is MarketSourceException or DbUpdateException or InvalidOperationException)
            {
                failed++;
                logger.SecCompanyFailed(ex is MarketSourceException m ? m.Code : ex.GetType().Name);
                if (++consecutive >= MaxConsecutiveFailures)
                {
                    stoppedBy = "too-many-failures";
                    break;
                }
            }
        }

        // The index days are done even when a company later failed: those companies are not lost (a failed read leaves them due), and a stop before the days finished keeps where it got to.
        if (last is { } through && through != state.IndexThrough)
        {
            await SaveStateAsync(s => s.IndexThrough = through, cancellationToken);
        }

        return new PhaseResult(targets.Count, ok, failed, stoppedBy);
    }

    /// <summary>Stores one company: its versions, when it was read, the latest filing date, the size a person can rank the unlinked by, and whether it reports in IFRS only.</summary>
    private async Task StoreAsync(Guid companyId, CompanyFacts facts, FxTable fx, CancellationToken cancellationToken, SecSubmission? submission = null, bool noFacts = false)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var now = clock.GetUtcNow();
        var company = await db.OfficialCompanies.FirstAsync(c => c.Id == companyId, cancellationToken);
        if (submission is not null)
        {
            SecProfile.Apply(company, submission, DateOnly.FromDateTime(now.UtcDateTime), now);
        }

        var accounts = OfficialYearsBuilder.Build(facts, ConceptMap.UsGaap, fx);
        await OfficialAccountsStore.ApplyAsync(db, company, MarketSources.Sec, accounts, now, cancellationToken);
        (company.FactsFetchedAt, company.LastAttemptAt, company.UpdatedAt) = (now, now, now);
        company.LastErrorCode = noFacts ? "no-facts" : null;
        company.PendingIfrsMap = accounts.PendingIfrsMap;
        if (accounts.Versions.Count > 0)
        {
            company.FactsFiledThrough = accounts.Versions.Max(v => v.FiledOn);
        }

        SetSize(company, accounts, fx);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Another replica stored the same company first: what it wrote is the same.
        }
    }

    /// <summary>The size of a company nothing prices: its public float, else its latest revenue, in euros at the rate of that date; unknown when the currency has no rate. Never called a market cap.</summary>
    private static void SetSize(OfficialCompany company, OfficialAccounts accounts, FxTable fx)
    {
        (decimal Value, string Currency, DateOnly Date, string Basis)? size = accounts.PublicFloat is { } pf
            ? (pf.Value, pf.Currency, pf.AsOf, "public-float")
            : accounts.Current.LastOrDefault(v => v.Figures.ContainsKey(FundamentalFigures.Revenue)) is { } year ? (year.Figures[FundamentalFigures.Revenue], year.Currency, year.PeriodEnd, "revenue") : null;
        if (size is not { } s)
        {
            return;
        }

        (company.SizeValue, company.SizeBasis, company.SizeCurrency) = (s.Value, s.Basis, s.Currency);
        company.SizeEur = fx.Convert(s.Value, s.Currency, "EUR", s.Date);
    }

    private async Task SaveStateAsync(Action<OfficialSourceState> change, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var state = await SecStates.LoadAsync(db, clock.GetUtcNow(), cancellationToken);
        change(state);
        state.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
    }
}
