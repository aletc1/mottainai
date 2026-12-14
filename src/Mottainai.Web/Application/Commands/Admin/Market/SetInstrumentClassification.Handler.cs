using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Classification;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class SetInstrumentClassificationHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock, ILogger<SetInstrumentClassificationHandler> logger) : IRequestHandler<SetInstrumentClassification, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(SetInstrumentClassification request, CancellationToken cancellationToken)
    {
        var taxonomy = Taxonomy.Current;
        var sector = request.SectorKey;
        var industry = string.IsNullOrWhiteSpace(request.IndustryKey) ? null : request.IndustryKey;
        if (!taxonomy.IsSector(sector) || (industry is not null && (!taxonomy.IsIndustry(industry) || taxonomy.SectorOf(industry) != sector)))
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-classification");
        }

        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail(ErrorKind.NotFound, "instrument-not-found");
        }

        var row = await db.InstrumentClassifications.FirstOrDefaultAsync(c => c.InstrumentId == instrument.Id, cancellationToken);
        var now = clock.GetUtcNow();
        if (row is null)
        {
            db.InstrumentClassifications.Add(new InstrumentClassification { InstrumentId = instrument.Id, SectorKey = sector, IndustryKey = industry, Origin = ClassificationOrigin.Manual, ClassifiedAt = now });
        }
        else
        {
            (row.SectorKey, row.IndustryKey, row.Origin, row.SourceLabel, row.ClassifiedAt) = (sector, industry, ClassificationOrigin.Manual, null, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.Override(current.UserId, "classification", instrument.Id);

        return Result.Ok();
    }
}
