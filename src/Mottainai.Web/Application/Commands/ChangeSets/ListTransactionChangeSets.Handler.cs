using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.ChangeSets;

public sealed class ListTransactionChangeSetsHandler(IAppDbContext db)
    : IRequestHandler<ListTransactionChangeSets, ValueTask<Result<IReadOnlyList<TransactionChangeSetDto>>>>
{
    private const int Limit = 20;

    public async ValueTask<Result<IReadOnlyList<TransactionChangeSetDto>>> Handle(ListTransactionChangeSets request, CancellationToken cancellationToken)
    {
        // The tenant filter makes another family's movement simply not exist.
        if (!await db.Transactions.AnyAsync(t => t.Id == request.TransactionId, cancellationToken))
        {
            return Result.Fail<IReadOnlyList<TransactionChangeSetDto>>(ErrorKind.NotFound, "transaction-not-found");
        }

        var rows = await db.ChangeSetItems
            .Where(i => i.TransactionId == request.TransactionId)
            .Join(db.ChangeSets, i => i.ChangeSetId, c => c.Id, (i, c) => new { c.Id, c.Kind, c.Status, c.Origin, i.Outcome, c.CreatedAt, c.AppliedAt, c.RuleId })
            .OrderByDescending(r => r.CreatedAt)
            .Take(Limit)
            .ToListAsync(cancellationToken);

        return Result.Ok<IReadOnlyList<TransactionChangeSetDto>>(
            rows.Select(r => new TransactionChangeSetDto(r.Id, r.Kind.ToString(), r.Status.ToString(), r.Origin.ToString(), r.Outcome.ToString(), r.CreatedAt, r.AppliedAt, r.RuleId)).ToList());
    }
}
