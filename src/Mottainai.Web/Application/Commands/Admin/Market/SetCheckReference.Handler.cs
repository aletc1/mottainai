using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class SetCheckReferenceHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock, ILogger<SetCheckReferenceHandler> logger) : IRequestHandler<SetCheckReference, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(SetCheckReference request, CancellationToken cancellationToken)
    {
        var label = request.Label?.Trim() ?? string.Empty;
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (label.Length is 0 or > SetCheckReference.MaxLabelLength || label.Any(char.IsControl)
            || request.Rate is < SetCheckReference.MinRate or > SetCheckReference.MaxRate
            || request.AsOf > today || request.AsOf < today.AddYears(-2))
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-reference");
        }

        var row = new MarketCheckReferenceRate { Rate = request.Rate, Label = label, AsOf = request.AsOf, SetAt = clock.GetUtcNow() };
        db.CheckReferenceRates.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        logger.CheckReference(current.UserId, row.Id);

        return Result.Ok();
    }
}
