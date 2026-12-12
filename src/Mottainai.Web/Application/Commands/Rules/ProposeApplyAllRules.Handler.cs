using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Rules;

public sealed class ProposeApplyAllRulesHandler(ChangePlanner planner, ChangeSetService changes, ICurrentUser current) : IRequestHandler<ProposeApplyAllRules, ValueTask<Result<ChangeSetDto>>>
{
    public async ValueTask<Result<ChangeSetDto>> Handle(ProposeApplyAllRules request, CancellationToken cancellationToken)
    {
        var plan = await planner.PlanAllAsync(cancellationToken);

        return await changes.CreateAsync(plan, new ChangeActor(current.UserId, request.Origin), applyNow: false, cancellationToken);
    }
}
