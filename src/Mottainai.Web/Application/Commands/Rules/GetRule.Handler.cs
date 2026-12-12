using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Rules;

public sealed class GetRuleHandler(IAppDbContext db) : IRequestHandler<GetRule, ValueTask<Result<RuleDetailDto>>>
{
    public async ValueTask<Result<RuleDetailDto>> Handle(GetRule request, CancellationToken cancellationToken)
    {
        var rule = await db.ClassificationRules.AsNoTracking().SingleOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (rule is null)
        {
            return Result.Fail<RuleDetailDto>(ErrorKind.NotFound, "rule-not-found");
        }

        var versions = await db.ClassificationRuleVersions.AsNoTracking().Where(v => v.RuleId == rule.Id).OrderByDescending(v => v.Version).ToListAsync(cancellationToken);

        return Result.Ok(new RuleDetailDto(
            ListRulesHandler.ToDto(rule),
            [.. versions.Select(v => new RuleVersionDto(v.Version, v.Name, v.Priority, v.IsActive, ListRulesHandler.Parse(v.Conditions), ListRulesHandler.Parse(v.Actions), v.CreatedAt))]));
    }
}
