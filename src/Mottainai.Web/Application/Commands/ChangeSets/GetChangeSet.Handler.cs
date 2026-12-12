using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.ChangeSets;

public sealed class GetChangeSetHandler(IAppDbContext db, ChangeSetService changes) : IRequestHandler<GetChangeSet, ValueTask<Result<ChangeSetDto>>>
{
    public async ValueTask<Result<ChangeSetDto>> Handle(GetChangeSet request, CancellationToken cancellationToken)
    {
        await changes.ExpireStaleAsync(cancellationToken);
        var set = await db.ChangeSets.AsNoTracking().SingleOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        return set is null ? Result.Fail<ChangeSetDto>(ErrorKind.NotFound, "change-set-not-found") : Result.Ok(ChangeSetMapper.ToDto(set));
    }
}
