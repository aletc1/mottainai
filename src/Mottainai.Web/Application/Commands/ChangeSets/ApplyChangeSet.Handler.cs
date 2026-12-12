using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.ChangeSets;

public sealed class ApplyChangeSetHandler(ChangeSetService changes, ICurrentUser current) : IRequestHandler<ApplyChangeSet, ValueTask<Result<ChangeSetDto>>>
{
    public async ValueTask<Result<ChangeSetDto>> Handle(ApplyChangeSet request, CancellationToken cancellationToken) =>
        await changes.ApplyAsync(request.Id, new ChangeActor(current.UserId, request.Origin), cancellationToken);
}
