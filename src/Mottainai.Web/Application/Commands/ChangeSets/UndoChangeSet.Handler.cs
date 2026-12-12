using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.ChangeSets;

public sealed class UndoChangeSetHandler(ChangeSetService changes, ICurrentUser current) : IRequestHandler<UndoChangeSet, ValueTask<Result<ChangeSetDto>>>
{
    public async ValueTask<Result<ChangeSetDto>> Handle(UndoChangeSet request, CancellationToken cancellationToken) =>
        await changes.UndoAsync(request.Id, new ChangeActor(current.UserId, request.Origin), cancellationToken);
}
