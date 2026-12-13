using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Investment;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Application.Commands.Investment;

public sealed class GetInstrumentAnalysisHandler(IAppDbContext db, IUserAccountStore users, TimeProvider clock)
    : IRequestHandler<GetInstrumentAnalysis, ValueTask<Result<InstrumentAnalysisDto>>>
{
    public async ValueTask<Result<InstrumentAnalysisDto>> Handle(GetInstrumentAnalysis request, CancellationToken cancellationToken)
    {
        var instrument = MarketKeys.IsValid(request.Key)
            ? await db.MarketInstruments.AsNoTracking().Where(i => i.Key == request.Key).Select(i => new { i.Id, i.AssetClass }).FirstOrDefaultAsync(cancellationToken)
            : null;
        if (instrument is null)
        {
            return Result.Fail<InstrumentAnalysisDto>(ErrorKind.NotFound, "instrument-not-found");
        }

        // Soft-deleted versions are filtered here, explicitly: a second global filter would replace the tenant one.
        var rows = await db.InstrumentAnalyses.AsNoTracking().Where(a => a.InstrumentId == instrument.Id && a.DeletedAt == null).OrderByDescending(a => a.Version).ToListAsync(cancellationToken);
        var zone = await AnalysisFreshness.ZoneAsync(db, cancellationToken);
        var now = clock.GetUtcNow();
        var people = (await users.GetUsersAsync(rows.Where(r => r.SavedByUserId != null).Select(r => r.SavedByUserId!.Value).Distinct().ToList(), cancellationToken)).ToDictionary(u => u.Id);
        string? SavedBy(Domain.Entities.InstrumentAnalysis row) =>
            row.SavedByUserId is { } id && people.TryGetValue(id, out var person) ? person.DisplayName ?? person.Email : null;

        var versions = rows
            .Select(r => new AnalysisVersionDto(r.Version, r.CreatedAt, SavedBy(r), r.McpClient, AnalysisFreshness.OutOfDateReason(r.CreatedAt, r.AssetClass, instrument.AssetClass, zone, now) is not null))
            .ToList();

        var chosen = request.Version is { } version ? rows.FirstOrDefault(r => r.Version == version) : rows.FirstOrDefault();
        if (request.Version is not null && chosen is null)
        {
            return Result.Fail<InstrumentAnalysisDto>(ErrorKind.NotFound, "analysis-not-found");
        }

        return Result.Ok(new InstrumentAnalysisDto(request.Key, chosen is null ? null : AnalysisMapper.ToDto(chosen, instrument.AssetClass, zone, now, SavedBy(chosen)), versions));
    }
}
