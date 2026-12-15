using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Writes an official company's accounts the way ADR 0017 says: <b>nothing is overwritten</b>. Every version the builder found (one per filing that stated or restated a year) is a row; the newest
/// of a fiscal year is the only current one and the others carry <c>superseded_at</c>, so "as known on X" is the version with the latest filing date at or before X. A run that finds nothing
/// new only confirms the current rows, so it can be repeated. Tracked EF only; the caller saves and treats a unique violation as the other replica having stored the same thing first.
/// </summary>
public static class OfficialAccountsStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    public static async Task<OfficialStoreResult> ApplyAsync(MottainaiDbContext db, OfficialCompany company, string source, OfficialAccounts accounts, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var stored = await db.FundamentalYears.Where(y => y.CompanyId == company.Id && y.Source == source).ToListAsync(cancellationToken);
        var (added, superseded, confirmed) = (0, 0, 0);
        foreach (var year in accounts.Versions.GroupBy(v => v.FiscalYear))
        {
            var versions = year.OrderBy(v => (v.FiledOn, v.Accession), PointInTime.KeyComparer).ToList();
            var newest = versions[^1];
            var rows = stored.Where(y => y.FiscalYear == year.Key).ToList();
            foreach (var version in versions)
            {
                if (rows.Any(r => r.FiledOn == version.FiledOn && r.Accession == version.Accession && Same(r, version)))
                {
                    continue;
                }

                // A filing that states a year again with the very same values (an ESEF report's comparative column, read on its own) adds nothing: the version it repeats stays the one known.
                var key = (version.FiledOn, version.Accession);
                if (rows.Where(r => PointInTime.Compare((r.FiledOn ?? DateOnly.MinValue, r.Accession ?? string.Empty), key) < 0)
                        .OrderBy(r => (r.FiledOn ?? DateOnly.MinValue, r.Accession ?? string.Empty), PointInTime.KeyComparer).LastOrDefault() is { } before && Same(before, version))
                {
                    continue;
                }

                // A version stored under the same filing with other values (the concept map or the rules changed) is replaced, not edited: the old row stays as history.
                foreach (var old in rows.Where(r => r.FiledOn == version.FiledOn && r.Accession == version.Accession && r.SupersededAt is null))
                {
                    old.SupersededAt = now;
                    superseded++;
                }

                var row = ToRow(company, source, version, now);
                row.SupersededAt = ReferenceEquals(version, newest) ? null : now;
                db.FundamentalYears.Add(row);
                rows.Add(row);
                added++;
            }

            // Exactly one current row per year: the newest version's.
            var current = rows.Where(r => r.SupersededAt is null).OrderBy(r => (r.FiledOn ?? DateOnly.MinValue, r.Accession ?? string.Empty), PointInTime.KeyComparer).ToList();
            foreach (var older in current.Take(Math.Max(0, current.Count - 1)))
            {
                older.SupersededAt = now;
                superseded++;
            }

            if (current.Count > 0 && db.Entry(current[^1]).State == EntityState.Unchanged)
            {
                current[^1].LastConfirmedAt = now;
                confirmed++;
            }
        }

        return new OfficialStoreResult(added, superseded, confirmed);
    }

    private static MarketFundamentalYear ToRow(OfficialCompany company, string source, OfficialYearVersion version, DateTimeOffset now)
    {
        var row = new MarketFundamentalYear
        {
            CompanyId = company.Id, FiscalYear = version.FiscalYear, PeriodEnd = version.PeriodEnd, Currency = version.Currency, DebtIncludesLeases = version.DebtIncludesLeases,
            Source = source, FiledOn = version.FiledOn, Accession = version.Accession, Form = version.Form, DateBasis = version.DateBasis,
            FigureNotes = JsonSerializer.Serialize(version.Notes, Json), FetchedAt = now, LastConfirmedAt = now,
        };
        foreach (var (name, value) in version.Figures)
        {
            row.SetFigure(name, value);
        }

        return row;
    }

    private static bool Same(MarketFundamentalYear row, OfficialYearVersion version) =>
        row.PeriodEnd == version.PeriodEnd && row.Currency == version.Currency && row.DebtIncludesLeases == version.DebtIncludesLeases
        && FundamentalFigures.All.All(f => row.Figure(f) == (version.Figures.TryGetValue(f, out var value) ? Math.Round(value, FundamentalFigures.ScaleOf(f), MidpointRounding.AwayFromZero) : null));
}
