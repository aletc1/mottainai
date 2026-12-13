using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Application.Commands.Investment;

public sealed class DeleteInstrumentAnalysisHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<DeleteInstrumentAnalysis, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(DeleteInstrumentAnalysis request, CancellationToken cancellationToken)
    {
        if (current.UserId is not { } userId)
        {
            return Result.Fail(ErrorKind.Forbidden, "no-family");
        }

        var instrumentId = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.Where(i => i.Key == request.Key).Select(i => (Guid?)i.Id).FirstOrDefaultAsync(cancellationToken) : null;
        if (instrumentId is null)
        {
            return Result.Fail(ErrorKind.NotFound, "instrument-not-found");
        }

        // The tenant filter makes another family's row invisible: it is "not found", never "forbidden".
        var row = await db.InstrumentAnalyses.FirstOrDefaultAsync(a => a.InstrumentId == instrumentId && a.Version == request.Version && a.DeletedAt == null, cancellationToken);
        if (row is null)
        {
            return Result.Fail(ErrorKind.NotFound, "analysis-not-found");
        }

        var now = clock.GetUtcNow();
        row.DeletedAt = now;
        row.DeletedByUserId = userId;
        db.AuditLog.Add(AuditEntries.Create(userId, "investment.analysis.deleted", now, nameof(Domain.Entities.InstrumentAnalysis), row.Id.ToString(), new { origin = "Ui", version = row.Version }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok();
    }
}
