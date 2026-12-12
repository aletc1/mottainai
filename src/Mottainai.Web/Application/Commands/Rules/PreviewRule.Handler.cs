using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Rules;

public sealed class PreviewRuleHandler(IAppDbContext db, RuleNormalizer normalizer, ChangePlanner planner, PlanPresenter presenter) : IRequestHandler<PreviewRule, ValueTask<Result<RulePreviewDto>>>
{
    public async ValueTask<Result<RulePreviewDto>> Handle(PreviewRule request, CancellationToken cancellationToken)
    {
        int? version = null;
        if (request.Id is { } id)
        {
            var current = await db.ClassificationRules.AsNoTracking().Where(r => r.Id == id).Select(r => new { r.Version }).SingleOrDefaultAsync(cancellationToken);
            if (current is null)
            {
                return Result.Fail<RulePreviewDto>(ErrorKind.NotFound, "rule-not-found");
            }

            version = current.Version + 1;
        }

        var normalized = await normalizer.NormalizeAsync(request.Conditions, request.Actions, cancellationToken);
        var nameOk = !string.IsNullOrWhiteSpace(request.Name) && request.Name.Trim().Length <= SaveRuleHandler.MaxNameLength;
        if (normalized.Errors.Count > 0 || !nameOk || request.Priority is < 0 or > SaveRuleHandler.MaxPriority)
        {
            IReadOnlyList<RuleError> errors = [.. normalized.Errors, .. nameOk ? [] : new[] { new RuleError("/name", "invalid-value") }, .. request.Priority is < 0 or > SaveRuleHandler.MaxPriority ? new[] { new RuleError("/priority", "invalid-value") } : []];

            return Result.Ok(new RulePreviewDto(errors, 0, 0, 0, [], 0, false, null, []));
        }

        var (compiled, _) = RuleParser.Compile(request.Id ?? Guid.NewGuid(), version ?? 1, request.Name.Trim(), request.Priority, normalized.Conditions, normalized.Actions);
        var plan = await planner.PlanRuleAsync(request.Enabled ? compiled : null, request.Id, version, cancellationToken);

        return Result.Ok(await presenter.PreviewAsync(plan, request.Origin, cancellationToken));
    }
}
