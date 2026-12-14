using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The first phase of the SEC run (INV-5): the companies listed on a US exchange (the tickers file, read weekly) and each one's own record (industry code, forms), which says whether it is in the
/// universe the facts are read for. A record is read once, then again after <c>ProfileMaxAge</c>; never-read companies go first. Ends early on a refusal or the time budget and resumes next night.
/// </summary>
public sealed class SecUniversePhase(IServiceScopeFactory scopes, ISecFilingsSource source, IOptions<MarketOptions> options, TimeProvider clock)
{
    private const int BatchSize = 100;
    private const int MaxConsecutiveFailures = 15;

    public async Task<PhaseResult> RunAsync(DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var sec = options.Value.Sec;
        try
        {
            await RefreshTickersAsync(sec, cancellationToken);
        }
        catch (MarketSourceException ex)
        {
            return new PhaseResult(0, 0, 0, ex.Code);
        }

        List<Guid> due;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var oldest = clock.GetUtcNow() - sec.ProfileMaxAge;
            due = await db.OfficialCompanies.Where(c => c.Source == MarketSources.Sec && (c.ProfileAt == null || c.ProfileAt < oldest))
                .OrderBy(c => c.ProfileAt == null ? 0 : 1).ThenBy(c => c.ProfileAt).ThenBy(c => c.Identifier)
                .Select(c => c.Id).ToListAsync(cancellationToken);
        }

        var (ok, failed, consecutive) = (0, 0, 0);
        foreach (var batch in due.Chunk(BatchSize))
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var companies = await db.OfficialCompanies.Where(c => batch.Contains(c.Id)).ToListAsync(cancellationToken);
            string? stopped = null;
            foreach (var company in companies.OrderBy(c => c.Identifier, StringComparer.Ordinal))
            {
                if (clock.GetUtcNow() >= deadline)
                {
                    stopped = "time-budget";
                    break;
                }

                try
                {
                    var submission = await source.GetSubmissionAsync(company.Identifier, cancellationToken);
                    SecProfile.Apply(company, submission, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), clock.GetUtcNow());
                    (ok, consecutive) = (ok + 1, 0);
                }
                catch (MarketSourceException ex) when (ex.Code is "rate-limited" or "unauthorised" or "network" or "timeout" or "not-configured")
                {
                    stopped = ex.Code;
                    break;
                }
                catch (MarketSourceException ex)
                {
                    (company.LastAttemptAt, company.LastErrorCode) = (clock.GetUtcNow(), ex.Code.Length > 40 ? ex.Code[..40] : ex.Code);
                    failed++;
                    if (++consecutive >= MaxConsecutiveFailures)
                    {
                        stopped = "too-many-failures";
                        break;
                    }
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            if (stopped is not null)
            {
                return new PhaseResult(due.Count, ok, failed, stopped);
            }
        }

        return new PhaseResult(due.Count, ok, failed);
    }

    /// <summary>Adds the companies of the tickers file that are new and refreshes the tickers of the others, at most once a week.</summary>
    private async Task RefreshTickersAsync(SecOptions sec, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var state = await SecStates.LoadAsync(db, now, cancellationToken);
        if (state.TickersAt is { } at && now - at < sec.TickersMaxAge)
        {
            return;
        }

        var listed = (await source.GetTickersAsync(cancellationToken)).Where(t => SecUniverseRules.IsUsExchange(t.Exchange))
            .GroupBy(t => t.Cik, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        var existing = await db.OfficialCompanies.Where(c => c.Source == MarketSources.Sec).ToDictionaryAsync(c => c.Identifier, StringComparer.Ordinal, cancellationToken);
        foreach (var (cik, rows) in listed)
        {
            var tickers = rows.Select(r => TickerNormaliser.Normalise(r.Ticker)).Where(t => t.Length > 0).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            var exchange = rows[0].Exchange is { } e && e.Length <= 20 ? e : null;
            if (existing.TryGetValue(cik, out var company))
            {
                if (!company.Tickers.SequenceEqual(tickers) || company.Exchange != exchange)
                {
                    (company.Tickers, company.Exchange, company.UpdatedAt) = (tickers, exchange, now);
                }

                continue;
            }

            db.OfficialCompanies.Add(new OfficialCompany
            {
                Source = MarketSources.Sec, Identifier = cik, Name = rows[0].Name.Length > 200 ? rows[0].Name[..200] : rows[0].Name, Country = "US", Region = HomeRegion.US,
                Tickers = tickers, Exchange = exchange, CreatedAt = now, UpdatedAt = now,
            });
        }

        (state.TickersAt, state.UpdatedAt) = (now, now);
        await db.SaveChangesAsync(cancellationToken);
    }
}
