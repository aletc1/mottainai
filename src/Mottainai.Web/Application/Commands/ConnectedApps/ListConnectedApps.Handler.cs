using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.OAuth;

namespace Mottainai.Web.Application.Commands.ConnectedApps;

public sealed class ListConnectedAppsHandler(IConnectedApps apps, ICurrentUser current)
    : IRequestHandler<ListConnectedApps, ValueTask<Result<IReadOnlyList<ConnectedApp>>>>
{
    public async ValueTask<Result<IReadOnlyList<ConnectedApp>>> Handle(ListConnectedApps request, CancellationToken cancellationToken) =>
        current.UserId is { } userId
            ? Result.Ok(await apps.ListAsync(userId, cancellationToken))
            : Result.Fail<IReadOnlyList<ConnectedApp>>(ErrorKind.Forbidden, "no-family");
}
