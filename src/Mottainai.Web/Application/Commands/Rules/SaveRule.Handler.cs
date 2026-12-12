using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Rules;

public sealed class SaveRuleHandler(IAppDbContext db, RuleNormalizer normalizer, ICurrentUser current, TimeProvider clock) : IRequestHandler<SaveRule, ValueTask<Result<RuleDto>>>
{
    public const int MaxNameLength = 200;
    public const int MaxPriority = 1_000_000;

    public async ValueTask<Result<RuleDto>> Handle(SaveRule request, CancellationToken cancellationToken)
    {
        var name = request.Name?.Trim() ?? "";
        if (name.Length is 0 or > MaxNameLength || request.Priority is < 0 or > MaxPriority)
        {
            return Result.Fail<RuleDto>(ErrorKind.Invalid, "invalid-rule");
        }

        var normalized = await normalizer.NormalizeAsync(request.Conditions, request.Actions, cancellationToken);
        if (normalized.Errors.Count > 0)
        {
            return Result.Fail<RuleDto>(ErrorKind.Invalid, "invalid-rule");
        }

        var now = clock.GetUtcNow();
        ClassificationRule rule;
        if (request.Id is { } id)
        {
            var existing = await db.ClassificationRules.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
            if (existing is null)
            {
                return Result.Fail<RuleDto>(ErrorKind.NotFound, "rule-not-found");
            }

            rule = existing;
            rule.Version++;
            rule.UpdatedByUserId = current.UserId;
        }
        else
        {
            rule = new ClassificationRule { Conditions = normalized.Conditions, Actions = normalized.Actions, CreatedByUserId = current.UserId, UpdatedByUserId = current.UserId };
            db.ClassificationRules.Add(rule);
        }

        rule.Name = name;
        rule.Priority = request.Priority;
        rule.IsActive = request.Enabled;
        rule.Conditions = normalized.Conditions;
        rule.Actions = normalized.Actions;

        db.ClassificationRuleVersions.Add(new ClassificationRuleVersion
        {
            RuleId = rule.Id, Version = rule.Version, Name = rule.Name, Priority = rule.Priority, IsActive = rule.IsActive, Conditions = rule.Conditions, Actions = rule.Actions, CreatedByUserId = current.UserId, CreatedAt = now,
        });

        // Ids and the version only: the conditions can hold a counterparty's name.
        db.AuditLog.Add(AuditEntries.Create(current.UserId, request.Id is null ? "classification.rule.created" : "classification.rule.updated", now, nameof(ClassificationRule), rule.Id.ToString(), new { origin = request.Origin.ToString(), version = rule.Version, enabled = rule.IsActive }));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two saves of the same rule at once: the second must read the first's version.
            return Result.Fail<RuleDto>(ErrorKind.Conflict, "rule-changed");
        }

        return Result.Ok(ListRulesHandler.ToDto(rule));
    }
}
