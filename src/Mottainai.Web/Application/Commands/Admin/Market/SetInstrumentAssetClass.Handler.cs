using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class SetInstrumentAssetClassHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock, ILogger<SetInstrumentAssetClassHandler> logger) : IRequestHandler<SetInstrumentAssetClass, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(SetInstrumentAssetClass request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<AssetClass>(request.AssetClass, ignoreCase: true, out var assetClass) || !Enum.IsDefined(assetClass))
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-type");
        }

        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail(ErrorKind.NotFound, "instrument-not-found");
        }

        instrument.AssetClass = assetClass;
        instrument.AssetClassOrigin = ClassOrigin.Manual;
        if (assetClass != AssetClass.Etp)
        {
            instrument.EtpKind = null;
        }

        instrument.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        logger.Override(current.UserId, "class", instrument.Id);

        return Result.Ok();
    }
}
