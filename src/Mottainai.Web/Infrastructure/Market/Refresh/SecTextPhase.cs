using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The text of annual reports for Claude (INV-5): for each company a stock is linked to, the latest two 10-Ks, cut into Items 1, 1A and 7 and stored with the filing's reference. One document at a
/// time. A 20-F or 40-F has no such Items and gets none. A filing whose Items could not be found is stored with no sections, so it is not asked for every night. Older filings are deleted.
/// </summary>
public sealed class SecTextPhase(IServiceScopeFactory scopes, ISecFilingsSource source, IOptions<MarketOptions> options, TimeProvider clock)
{
    private const int KeepFilings = 2;
    private static readonly string[] TenKForms = ["10-K", "10-K405", "10-KT"];

    public async Task<PhaseResult> RunAsync(DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var sec = options.Value.Sec;
        List<(Guid Id, string Cik)> due;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var linked = db.MarketInstruments.Where(i => i.OfficialCompanyId != null).Select(i => i.OfficialCompanyId!.Value);
            var rows = await db.OfficialCompanies.AsNoTracking()
                .Where(c => c.Source == MarketSources.Sec && c.InUniverse && c.LastAnnualFiledOn != null && TenKForms.Contains(c.LastAnnualForm!) && linked.Contains(c.Id)
                    && !db.OfficialFilings.Any(f => f.CompanyId == c.Id && f.FiledOn >= c.LastAnnualFiledOn))
                .OrderBy(c => c.Identifier).Take(sec.TextsPerRun).Select(c => new { c.Id, c.Identifier }).ToListAsync(cancellationToken);
            due = [.. rows.Select(r => (r.Id, r.Identifier))];
        }

        var (ok, failed) = (0, 0);
        foreach (var (id, cik) in due)
        {
            if (clock.GetUtcNow() >= deadline)
            {
                return new PhaseResult(due.Count, ok, failed, "time-budget");
            }

            try
            {
                await StoreAsync(id, cik, sec, cancellationToken);
                ok++;
            }
            catch (MarketSourceException ex) when (ex.Code is "rate-limited" or "unauthorised" or "network" or "timeout" or "not-configured")
            {
                return new PhaseResult(due.Count, ok, failed, ex.Code);
            }
            catch (MarketSourceException)
            {
                failed++;
            }
        }

        return new PhaseResult(due.Count, ok, failed);
    }

    private async Task StoreAsync(Guid companyId, string cik, SecOptions sec, CancellationToken cancellationToken)
    {
        var submission = await source.GetSubmissionAsync(cik, cancellationToken);
        var latest = (submission?.Filings ?? []).Where(f => TenKForms.Contains(f.Form, StringComparer.OrdinalIgnoreCase) && f.PrimaryDocument is not null)
            .OrderByDescending(f => f.FiledOn).Take(KeepFilings).ToList();

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var now = clock.GetUtcNow();
        var stored = await db.OfficialFilings.Where(f => f.CompanyId == companyId).ToListAsync(cancellationToken);
        foreach (var filing in latest.Where(f => stored.All(s => s.Accession != f.Accession)))
        {
            var html = await source.GetFilingDocumentAsync(cik, filing.Accession, filing.PrimaryDocument!, cancellationToken);
            // A document the SEC does not have is stored as a filing with no sections, so it is not asked for again every night.
            var cuts = html is null ? [] : TenKSections.Cut(HtmlToText.Convert(html));
            var row = new OfficialFiling
            {
                CompanyId = companyId, Accession = filing.Accession, Form = filing.Form, FiledOn = filing.FiledOn, PeriodEnd = filing.ReportDate ?? filing.FiledOn,
                DocumentUrl = $"{sec.ArchivesBaseUrl}/Archives/edgar/data/{long.Parse(cik, System.Globalization.CultureInfo.InvariantCulture)}/{filing.Accession.Replace("-", string.Empty, StringComparison.Ordinal)}/{filing.PrimaryDocument}",
                Language = "en", FetchedAt = now,
            };
            db.OfficialFilings.Add(row);
            stored.Add(row);
            var ordinal = 0;
            foreach (var cut in cuts)
            {
                db.FilingSections.Add(new FilingSection { FilingId = row.Id, Key = cut.Key, Ordinal = ++ordinal, Heading = cut.Heading, Text = cut.Text, EstimatedTokens = TokenEstimate.Of(cut.Text) });
            }
        }

        // Only the latest two stay: the sections of an older filing go first (nothing cascades), then the filing.
        var keep = stored.OrderByDescending(f => f.FiledOn).Take(KeepFilings).Select(f => f.Id).ToHashSet();
        foreach (var old in stored.Where(f => !keep.Contains(f.Id) && db.Entry(f).State != EntityState.Added).ToList())
        {
            db.FilingSections.RemoveRange(await db.FilingSections.Where(s => s.FilingId == old.Id).ToListAsync(cancellationToken));
            db.OfficialFilings.Remove(old);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
