using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

public sealed class GetFocusChangesHandler(IAppDbContext db) : IRequestHandler<GetFocusChanges, ValueTask<Result<FocusChangesDto>>>
{
    public async ValueTask<Result<FocusChangesDto>> Handle(GetFocusChanges request, CancellationToken cancellationToken)
    {
        if (!FocusScope.TryParse(request.Scope ?? FocusScope.Global, out var scope))
        {
            return Result.Fail<FocusChangesDto>(ErrorKind.Invalid, "invalid-scope");
        }

        var run = await FunnelReader.ResolveRunAsync(db, request.Run, cancellationToken);
        if (run is null)
        {
            return Result.Fail<FocusChangesDto>(ErrorKind.NotFound, request.Run is null ? "no-funnel-run" : "run-not-found");
        }

        var moves = await FunnelReader.MovementsAsync(db, run, scope, cancellationToken);
        var ids = moves.Select(m => m.InstrumentId).ToList();
        var names = await db.MarketInstruments.AsNoTracking().Where(i => ids.Contains(i.Id)).Select(i => new { i.Id, i.Key, i.Name }).ToDictionaryAsync(i => i.Id, i => (i.Key, i.Name), cancellationToken);
        var previous = await FunnelReader.PreviousAsync(db, run, cancellationToken);

        return Result.Ok(new FocusChangesDto(FunnelReader.Info(run), previous is null ? null : FunnelReader.Info(previous), scope.Text, [.. moves.Where(m => names.ContainsKey(m.InstrumentId)).Select(m => FocusRows.Movement(m, names))]));
    }
}
