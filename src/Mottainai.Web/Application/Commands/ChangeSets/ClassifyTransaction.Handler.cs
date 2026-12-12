using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.ChangeSets;

public sealed class ClassifyTransactionHandler(IAppDbContext db, ChangePlanner planner, ChangeSetService changes, ManualChangeValidator validator, ICurrentUser current)
    : IRequestHandler<ClassifyTransaction, ValueTask<Result<ChangeSetDto>>>
{
    public async ValueTask<Result<ChangeSetDto>> Handle(ClassifyTransaction request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateAsync(request.Change, cancellationToken) is { } error)
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.Invalid, error);
        }

        var plan = await planner.PlanManualAsync(db.Transactions.Where(t => t.Id == request.TransactionId), request.Change, ChangeSetKind.Manual, cancellationToken);
        if (plan.Scanned == 0)
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.NotFound, "transaction-not-found");
        }

        return await changes.CreateAsync(plan, new ChangeActor(current.UserId, request.Origin), applyNow: true, cancellationToken);
    }
}
