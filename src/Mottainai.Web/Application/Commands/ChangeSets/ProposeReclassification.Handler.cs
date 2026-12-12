using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.ChangeSets;

public sealed class ProposeReclassificationHandler(IAppDbContext db, ChangePlanner planner, ChangeSetService changes, ManualChangeValidator validator, ICurrentUser current)
    : IRequestHandler<ProposeReclassification, ValueTask<Result<ChangeSetDto>>>
{
    public const int MaxIds = 50_000;

    public async ValueTask<Result<ChangeSetDto>> Handle(ProposeReclassification request, CancellationToken cancellationToken)
    {
        if ((request.TransactionIds is null) == (request.Filter is null) || request.TransactionIds is { Count: 0 or > MaxIds })
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.Invalid, "invalid-selection");
        }

        if (await validator.ValidateAsync(request.Change, cancellationToken) is { } error)
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.Invalid, error);
        }

        IQueryable<Transaction> selection;
        if (request.TransactionIds is { } ids)
        {
            var set = ids.Distinct().ToList();
            selection = db.Transactions.Where(t => set.Contains(t.Id));
        }
        else
        {
            var (resolved, filterError) = await TransactionFilterApplier.ResolveAsync(db, request.Filter!, cancellationToken);
            if (resolved is null)
            {
                return Result.Fail<ChangeSetDto>(ErrorKind.Invalid, filterError!);
            }

            selection = TransactionFilterApplier.Apply(db, db.Transactions, resolved);
        }

        var plan = await planner.PlanManualAsync(selection, request.Change, ChangeSetKind.Reclassify, cancellationToken);

        return await changes.CreateAsync(plan, new ChangeActor(current.UserId, request.Origin), applyNow: false, cancellationToken);
    }
}
