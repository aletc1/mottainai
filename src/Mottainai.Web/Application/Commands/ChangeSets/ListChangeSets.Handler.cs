using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.ChangeSets;

public sealed class ListChangeSetsHandler(IAppDbContext db, ChangeSetService changes) : IRequestHandler<ListChangeSets, ValueTask<Result<ChangeSetPageDto>>>
{
    public const int MaxPageSize = 100;

    public async ValueTask<Result<ChangeSetPageDto>> Handle(ListChangeSets request, CancellationToken cancellationToken)
    {
        await changes.ExpireStaleAsync(cancellationToken);
        var page = Math.Clamp(request.Page, 1, 1_000_000);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var total = await db.ChangeSets.CountAsync(cancellationToken);
        var rows = await db.ChangeSets.AsNoTracking().OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        return Result.Ok(new ChangeSetPageDto([.. rows.Select(ChangeSetMapper.ToDto)], total, page, pageSize));
    }
}
