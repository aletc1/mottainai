using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Rules;

public sealed class SetRuleEnabledHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<SetRuleEnabled, ValueTask<Result<RuleDto>>>
{
    public async ValueTask<Result<RuleDto>> Handle(SetRuleEnabled request, CancellationToken cancellationToken)
    {
        var rule = await db.ClassificationRules.SingleOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (rule is null)
        {
            return Result.Fail<RuleDto>(ErrorKind.NotFound, "rule-not-found");
        }

        if (rule.IsActive == request.Enabled)
        {
            return Result.Ok(ListRulesHandler.ToDto(rule));
        }

        var now = clock.GetUtcNow();
        rule.IsActive = request.Enabled;
        rule.Version++;
        rule.UpdatedByUserId = current.UserId;
        db.ClassificationRuleVersions.Add(new ClassificationRuleVersion
        {
            RuleId = rule.Id, Version = rule.Version, Name = rule.Name, Priority = rule.Priority, IsActive = rule.IsActive, Conditions = rule.Conditions, Actions = rule.Actions, CreatedByUserId = current.UserId, CreatedAt = now,
        });
        db.AuditLog.Add(AuditEntries.Create(current.UserId, request.Enabled ? "classification.rule.enabled" : "classification.rule.disabled", now, nameof(ClassificationRule), rule.Id.ToString(), new { origin = request.Origin.ToString(), version = rule.Version }));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Result.Fail<RuleDto>(ErrorKind.Conflict, "rule-changed");
        }

        return Result.Ok(ListRulesHandler.ToDto(rule));
    }
}
