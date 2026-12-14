using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class ClearInstrumentClassificationHandler(IAppDbContext db, ICurrentUser current, ILogger<ClearInstrumentClassificationHandler> logger) : IRequestHandler<ClearInstrumentClassification, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(ClearInstrumentClassification request, CancellationToken cancellationToken)
    {
        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail(ErrorKind.NotFound, "instrument-not-found");
        }

        var row = await db.InstrumentClassifications.FirstOrDefaultAsync(c => c.InstrumentId == instrument.Id && c.Origin == ClassificationOrigin.Manual, cancellationToken);
        if (row is not null)
        {
            db.InstrumentClassifications.Remove(row);
            await db.SaveChangesAsync(cancellationToken);
            logger.Override(current.UserId, "classification", instrument.Id);
        }

        return Result.Ok();
    }
}
