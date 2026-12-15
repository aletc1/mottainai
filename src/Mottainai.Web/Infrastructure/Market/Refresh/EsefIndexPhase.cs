using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The register's index, walked forward (INV-5 part B): reports in the order the register added them, from the newest day already taken, so the first walk (28 pages) resumes where the time budget cut it
/// and a later night reads only what is new. Each page is stored whole (companies by LEI, reports by the register's id) and the cursor moves only after it is saved. Nothing is read from a report here.
/// </summary>
public sealed class EsefIndexPhase(IServiceScopeFactory scopes, IEuropeanFilingsSource source, IOptions<MarketOptions> options, TimeProvider clock)
{
    public async Task<PhaseResult> RunAsync(DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var esef = options.Value.Esef;
        DateTimeOffset? cursor;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            cursor = (await db.OfficialSourceStates.AsNoTracking().FirstOrDefaultAsync(s => s.Source == MarketSources.Esef, cancellationToken))?.IndexCursorAt;
        }

        var (seen, added) = (0, 0);
        try
        {
            while (true)
            {
                if (clock.GetUtcNow() >= deadline)
                {
                    return new PhaseResult(seen, added, 0, "time-budget");
                }

                var page = await source.GetIndexAsync(cursor, esef.IndexPageSize, cancellationToken);
                var stored = await StorePageAsync(page.Entries, cancellationToken);
                seen += page.Entries.Count;
                added += stored.Added;
                var newest = page.Entries.Count == 0 ? cursor : page.Entries.Max(e => e.AddedAt);
                // The cursor's own report comes back first (the filter is inclusive), so a page that stays on the same instant must still move on, or a crowd of reports added in one instant would be read forever.
                var next = newest == cursor && page.Entries.Count >= esef.IndexPageSize ? newest?.AddTicks(10) : newest;
                if (next != cursor)
                {
                    await SaveCursorAsync(next, cancellationToken);
                    cursor = next;
                }

                if (page.Entries.Count < esef.IndexPageSize)
                {
                    return new PhaseResult(seen, added, 0);
                }
            }
        }
        catch (MarketSourceException ex)
        {
            return new PhaseResult(seen, added, 0, ex.Code);
        }
    }

    private async Task<(int Added, int Companies)> StorePageAsync(IReadOnlyList<EsefIndexEntry> entries, CancellationToken cancellationToken)
    {
        if (entries.Count == 0)
        {
            return (0, 0);
        }

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var now = clock.GetUtcNow();
        var leis = entries.Select(e => e.Lei).Distinct(StringComparer.Ordinal).ToList();
        var companies = await db.OfficialCompanies.Where(c => c.Source == MarketSources.Esef && leis.Contains(c.Identifier)).ToDictionaryAsync(c => c.Identifier, StringComparer.Ordinal, cancellationToken);
        var ids = entries.Select(e => e.ReportId).Distinct(StringComparer.Ordinal).ToList();
        var reports = await db.OfficialReports.Where(r => ids.Contains(r.ReportId)).ToDictionaryAsync(r => r.ReportId, StringComparer.Ordinal, cancellationToken);
        var (added, newCompanies) = (0, 0);
        foreach (var entry in entries.OrderBy(e => e.AddedAt).ThenBy(e => e.ReportId, StringComparer.Ordinal))
        {
            if (!companies.TryGetValue(entry.Lei, out var company))
            {
                company = new OfficialCompany
                {
                    Source = MarketSources.Esef, Identifier = entry.Lei, Name = entry.Name, Country = entry.Country, Region = EsefCountries.RegionOf(entry.Country), InUniverse = true,
                    LastAnnualForm = OfficialYearsBuilder.EsefForm, CreatedAt = now, UpdatedAt = now,
                };
                db.OfficialCompanies.Add(company);
                companies[entry.Lei] = company;
                newCompanies++;
            }
            else if (entry.Name.Length > 0 && company.Name != entry.Name)
            {
                (company.Name, company.UpdatedAt) = (entry.Name, now);
            }

            var known = (entry.PublishedAt ?? entry.AddedAt).UtcDateTime;
            var day = DateOnly.FromDateTime(known);
            if (company.LastAnnualFiledOn is null || day > company.LastAnnualFiledOn)
            {
                company.LastAnnualFiledOn = day;
            }

            if (reports.TryGetValue(entry.ReportId, out var report))
            {
                // A report already read keeps the date its figures were stamped with; one not read yet follows the register.
                if (report.ReadAt is null)
                {
                    (report.AddedAt, report.PublishedAt, report.JsonUrl, report.ReportUrl, report.UpdatedAt) = (entry.AddedAt, entry.PublishedAt, entry.JsonUrl, entry.ReportUrl, now);
                }

                continue;
            }

            var row = new OfficialReport
            {
                CompanyId = company.Id, ReportId = entry.ReportId, PeriodEnd = entry.PeriodEnd, AddedAt = entry.AddedAt, PublishedAt = entry.PublishedAt, JsonUrl = entry.JsonUrl, ReportUrl = entry.ReportUrl, UpdatedAt = now,
            };
            db.OfficialReports.Add(row);
            reports[entry.ReportId] = row;
            added++;
        }

        await db.SaveChangesAsync(cancellationToken);

        return (added, newCompanies);
    }

    private async Task SaveCursorAsync(DateTimeOffset? cursor, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var state = await SecStates.LoadAsync(db, clock.GetUtcNow(), cancellationToken, MarketSources.Esef);
        (state.IndexCursorAt, state.UpdatedAt) = (cursor, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }
}
