using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Rules;

public sealed class ProposeRuleApplyHandler(IAppDbContext db, ChangePlanner planner, ChangeSetService changes, ICurrentUser current) : IRequestHandler<ProposeRuleApply, ValueTask<Result<ChangeSetDto>>>
{
    public async ValueTask<Result<ChangeSetDto>> Handle(ProposeRuleApply request, CancellationToken cancellationToken)
    {
        var rule = await db.ClassificationRules.AsNoTracking().SingleOrDefaultAsync(r => r.Id == request.RuleId, cancellationToken);
        if (rule is null)
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.NotFound, "rule-not-found");
        }

        var (compiled, errors) = RuleParser.Compile(rule.Id, rule.Version, rule.Name, rule.Priority, rule.Conditions, rule.Actions);
        if (errors.Count > 0)
        {
            return Result.Fail<ChangeSetDto>(ErrorKind.Invalid, "invalid-rule");
        }

        var plan = await planner.PlanRuleAsync(rule.IsActive ? compiled : null, rule.Id, rule.Version, cancellationToken);

        return await changes.CreateAsync(plan, new ChangeActor(current.UserId, request.Origin), applyNow: false, cancellationToken);
    }
}
