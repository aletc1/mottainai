using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class QueueMarketRunHandler(IMarketRefreshTrigger trigger, ExchangeCalendar calendar, ICurrentUser current, ILogger<QueueMarketRunHandler> logger) : IRequestHandler<QueueMarketRun, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(QueueMarketRun request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<MarketRunKind>(request.Kind, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-kind");
        }

        string scope;
        switch (kind)
        {
            case MarketRunKind.EndOfDay:
                scope = request.Scope?.ToUpperInvariant() ?? string.Empty;
                if (scope == "CRYPTO" || !calendar.Venues.Contains(scope))
                {
                    return Result.Fail(ErrorKind.Invalid, "invalid-scope");
                }

                break;
            case MarketRunKind.Crypto:
                scope = "CRYPTO";
                break;
            case MarketRunKind.Fx:
                scope = "ECB";
                break;
            default:
                scope = "*";
                break;
        }

        var queued = await trigger.QueueAsync(kind, scope, cancellationToken);
        var outcome = queued ? "queued" : "already-active";
        var kindName = kind.ToString();
        logger.RunQueued(current.UserId, kindName, scope, outcome);

        return queued ? Result.Ok() : Result.Fail(ErrorKind.Conflict, "run-already-active");
    }
}
