using System.Text.Json;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Investment;

namespace Mottainai.Web.Application.Commands.Investment;

public sealed class SaveInstrumentAnalysisHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<SaveInstrumentAnalysis, ValueTask<Result<SavedAnalysisDto>>>
{
    private const int MaxClientLength = 200;

    public async ValueTask<Result<SavedAnalysisDto>> Handle(SaveInstrumentAnalysis request, CancellationToken cancellationToken)
    {
        if (current.UserId is not { } userId)
        {
            return Result.Fail<SavedAnalysisDto>(ErrorKind.Forbidden, "no-family");
        }

        if (!AnalysisSchema.IsValidLanguage(request.Language))
        {
            return Result.Fail<SavedAnalysisDto>(ErrorKind.Invalid, "analysis-invalid-language");
        }

        var validation = AnalysisSchema.Validate(request.Sections);
        if (!validation.IsValid)
        {
            return Result.Fail<SavedAnalysisDto>(ErrorKind.Invalid, validation.Code!);
        }

        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail<SavedAnalysisDto>(ErrorKind.NotFound, "instrument-not-found");
        }

        var sections = JsonSerializer.Serialize(validation.Sections);
        var context = JsonSerializer.Serialize(await StampAsync(instrument, cancellationToken));

        // Two saves can race for the same version: the unique index lets one win and the other re-reads and takes the next number.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var result = await TrySaveAsync(instrument, request, userId, sections, context, cancellationToken);
            if (result is not null)
            {
                return result;
            }

            db.ChangeTracker.Clear();
        }

        return Result.Fail<SavedAnalysisDto>(ErrorKind.Conflict, "analysis-save-conflict");
    }

    private async Task<Result<SavedAnalysisDto>?> TrySaveAsync(Domain.Market.MarketInstrument instrument, SaveInstrumentAnalysis request, Guid userId, string sections, string context, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        // Deleted versions count too: a version number is never reused.
        var last = await db.InstrumentAnalyses.Where(a => a.InstrumentId == instrument.Id).MaxAsync(a => (int?)a.Version, cancellationToken) ?? 0;
        var client = request.Client is { Length: > MaxClientLength } text ? text[..MaxClientLength] : request.Client;
        var row = new InstrumentAnalysis
        {
            InstrumentId = instrument.Id,
            Version = last + 1,
            SchemaVersion = AnalysisSchema.CurrentVersion,
            Language = request.Language,
            Sections = sections,
            Context = context,
            AssetClass = instrument.AssetClass,
            SavedByUserId = userId,
            McpClient = client,
            Origin = request.Origin,
            CreatedAt = now,
        };
        db.InstrumentAnalyses.Add(row);

        // The cap counts what the family can still see: the oldest live versions are hidden (a soft delete, like the app's own) when the new one would be the 21st.
        // They stay in the table, so a hostile run of saves cannot destroy earlier analyses for good.
        var live = await db.InstrumentAnalyses.Where(a => a.InstrumentId == instrument.Id && a.DeletedAt == null).OrderByDescending(a => a.Version).ToListAsync(cancellationToken);
        var excess = live.Where(a => a.Id != row.Id).Skip(AnalysisSchema.MaxVersionsPerAsset - 1).ToList();
        foreach (var old in excess)
        {
            old.DeletedAt = now;
        }

        db.AuditLog.Add(AuditEntries.Create(userId, "investment.analysis.saved", now, nameof(InstrumentAnalysis), row.Id.ToString(), new { origin = request.Origin.ToString(), version = row.Version, schemaVersion = row.SchemaVersion, removed = excess.Count }));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The unique index of (family, instrument, version) refuses a racing save. Whether it was that is read from the data (the version is now taken), not guessed from the
            // error: anything else (a malformed value, a lost connection) is a real failure and must not be reported as a race.
            db.ChangeTracker.Clear();
            var taken = await db.InstrumentAnalyses.AnyAsync(a => a.InstrumentId == instrument.Id && a.Version == row.Version, cancellationToken);
            if (!taken)
            {
                throw;
            }

            return null;
        }

        return Result.Ok(new SavedAnalysisDto(row.Version, row.SchemaVersion, now, excess.Count));
    }

    /// <summary>What the app knew when the analysis was written, read from stored data only (a save never fetches). Dates, sources and the class: no prices.</summary>
    private async Task<object> StampAsync(Domain.Market.MarketInstrument instrument, CancellationToken cancellationToken)
    {
        var quote = await db.MarketQuotes.AsNoTracking().Where(q => q.InstrumentId == instrument.Id).Select(q => new { q.Source, q.FetchedAt, q.MarketTime }).FirstOrDefaultAsync(cancellationToken);
        var risk = await db.InstrumentRiskMetrics.AsNoTracking().Where(r => r.InstrumentId == instrument.Id).Select(r => new { r.Basis, r.AsOfDate, r.YearsOfHistory }).ToListAsync(cancellationToken);
        var bars = await db.MarketDailyBars.AsNoTracking().Where(b => b.InstrumentId == instrument.Id).GroupBy(_ => 1).Select(g => new { First = g.Min(b => b.BarDate), Last = g.Max(b => b.BarDate) }).FirstOrDefaultAsync(cancellationToken);
        var barSource = bars is null ? null : await db.MarketDailyBars.AsNoTracking().Where(b => b.InstrumentId == instrument.Id && b.BarDate == bars.Last).Select(b => b.Source).FirstOrDefaultAsync(cancellationToken);

        return new
        {
            assetClass = instrument.AssetClass.ToString().ToLowerInvariant(),
            quote = quote is null ? null : new { source = quote.Source, fetchedAt = quote.FetchedAt, marketTime = quote.MarketTime },
            risk = risk.ToDictionary(r => r.Basis.ToString(), r => new { asOfDate = r.AsOfDate, yearsOfHistory = r.YearsOfHistory }),
            history = bars is null ? null : new { from = bars.First, to = bars.Last, source = barSource },
        };
    }
}
