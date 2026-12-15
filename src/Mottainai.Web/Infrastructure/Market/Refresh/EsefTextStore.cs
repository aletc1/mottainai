using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Stores the tagged notes of an ESEF report as the named sections of a filing (INV-5 part B): HTML to plain text (never kept as markup), each section cut at <see cref="EsefNotes.MaxSectionChars"/>,
/// all sections of a report at <see cref="EsefNotes.MaxReportChars"/>, the heading the application's label. Only the latest two filings of a company stay. Tracked EF; the caller saves.
/// </summary>
public static class EsefTextStore
{
    public const int KeepFilings = 2;

    public static async Task<int> ApplyAsync(MottainaiDbContext db, OfficialCompany company, EsefReportRef report, DateOnly periodEnd, string documentUrl, EsefReportRead read, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (read.Notes.Count == 0 || await db.OfficialFilings.AnyAsync(f => f.CompanyId == company.Id && f.Accession == report.Accession, cancellationToken))
        {
            return 0;
        }

        var filing = new OfficialFiling
        {
            CompanyId = company.Id, Accession = report.Accession, Form = OfficialYearsBuilder.EsefForm, FiledOn = report.Filed, PeriodEnd = periodEnd, DocumentUrl = documentUrl.Length > 500 ? documentUrl[..500] : documentUrl,
            Language = read.Language, FetchedAt = now,
        };
        var (ordinal, total) = (0, 0);
        var sections = new List<FilingSection>();
        foreach (var note in read.Notes.OrderBy(n => Array.IndexOf([.. EsefNotes.LabelByKey.Keys], n.Key)))
        {
            if (!EsefNotes.LabelByKey.TryGetValue(note.Key, out var label) || total >= EsefNotes.MaxReportChars)
            {
                continue;
            }

            var text = HtmlToText.Convert(note.Html).Trim();
            if (text.Length == 0)
            {
                continue;
            }

            text = text[..Math.Min(text.Length, Math.Min(EsefNotes.MaxSectionChars, EsefNotes.MaxReportChars - total))];
            total += text.Length;
            sections.Add(new FilingSection { FilingId = filing.Id, Key = note.Key, Ordinal = ++ordinal, Heading = label, Text = text, EstimatedTokens = TokenEstimate.Of(text) });
        }

        if (sections.Count == 0)
        {
            return 0;
        }

        // Only the latest two stay: a filing older than both stored ones is not added, and the sections of an older stored filing go first (nothing cascades), then the filing.
        var stored = await db.OfficialFilings.Where(f => f.CompanyId == company.Id).ToListAsync(cancellationToken);
        var keep = stored.Append(filing).DistinctBy(f => f.Id).OrderByDescending(f => f.FiledOn).ThenByDescending(f => f.PeriodEnd).Take(KeepFilings).Select(f => f.Id).ToHashSet();
        if (!keep.Contains(filing.Id))
        {
            return 0;
        }

        db.OfficialFilings.Add(filing);
        db.FilingSections.AddRange(sections);
        foreach (var old in stored.Where(f => !keep.Contains(f.Id)))
        {
            db.FilingSections.RemoveRange(await db.FilingSections.Where(s => s.FilingId == old.Id).ToListAsync(cancellationToken));
            db.OfficialFilings.Remove(old);
        }

        return sections.Count;
    }
}
