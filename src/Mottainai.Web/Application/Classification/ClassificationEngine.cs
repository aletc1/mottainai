using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// The precedence of docs/decisions/0012-classification-precedence.md, as a pure function: what a movement's classification should be, given its current one and the family's rules.
/// <list type="number">
/// <item>Manual (locked): the category and the movement type never change.</item>
/// <item>Rule: enabled rules by priority; the first match with a category sets it, the first with a movement type sets that, and every match adds its tags (a union).</item>
/// <item>MCC: the map's category.</item>
/// <item>System: a classification from before the rules engine stays until something above replaces it.</item>
/// </list>
/// Nothing matching leaves the movement uncategorised. A person's tags are never removed; a rule's tags are removed when no rule adds them any more.
/// </summary>
public static class ClassificationEngine
{
    /// <param name="row">The movement.</param>
    /// <param name="current">Its classification today.</param>
    /// <param name="rules">Enabled rules, sorted by priority and then by id.</param>
    /// <param name="context">What the family looks like.</param>
    public static ClassificationState Evaluate(RuleInput row, ClassificationState current, IReadOnlyList<CompiledRule> rules, ClassificationContext context)
    {
        var matches = new List<CompiledRule>();
        foreach (var rule in rules)
        {
            if (rule.Matches(row, context))
            {
                matches.Add(rule);
            }
        }

        var locked = current.Locked || current.Source == ClassificationSource.Manual;
        var (category, source, ruleId) = locked ? (current.CategoryId, current.Source, current.RuleId) : ChooseCategory(row, current, matches, context);
        var movement = locked ? current.MovementType : ChooseMovementType(row, category, matches, context);

        return new ClassificationState(category, movement, source, ruleId, current.Locked, ChooseTags(current, matches, context), current.ChangeSetId);
    }

    private static (Guid? Category, ClassificationSource? Source, Guid? RuleId) ChooseCategory(RuleInput row, ClassificationState current, List<CompiledRule> matches, ClassificationContext context)
    {
        var byRule = matches.FirstOrDefault(r => r.Actions.CategoryId is { } id && context.ActiveCategories.Contains(id));
        if (byRule is not null)
        {
            return (byRule.Actions.CategoryId, ClassificationSource.Rule, byRule.Id);
        }

        if (context.Mcc.Resolve(row.Mcc) is { } byMcc)
        {
            return (byMcc, ClassificationSource.Mcc, null);
        }

        // Nothing above decides: what was there before the rules engine (or an AI) stays.
        return current.CategoryId is not null && current.Source is ClassificationSource.System or ClassificationSource.AI
            ? (current.CategoryId, current.Source, null)
            : (null, null, null);
    }

    private static MovementType ChooseMovementType(RuleInput row, Guid? category, List<CompiledRule> matches, ClassificationContext context)
    {
        return matches.FirstOrDefault(r => r.Actions.MovementType is not null)?.Actions.MovementType is { } byRule ? byRule : DeriveMovementType(row, category, context);
    }

    /// <summary>What a movement is when nobody says so: a transfer, saving or refund category implies it, otherwise the sign decides.</summary>
    public static MovementType DeriveMovementType(RuleInput row, Guid? category, ClassificationContext context)
    {
        if (category is { } id && context.CategoryKinds.TryGetValue(id, out var kind))
        {
            switch (kind)
            {
                case CategoryKind.Transfer:
                    return MovementType.InternalTransfer;
                case CategoryKind.Saving:
                    return MovementType.Saving;
                case CategoryKind.Refund:
                    return MovementType.Refund;
            }
        }

        return row.Amount < 0 ? MovementType.Expense : MovementType.Income;
    }

    private static List<TagState> ChooseTags(ClassificationState current, List<CompiledRule> matches, ClassificationContext context)
    {
        // A person's (or the system's) tags stay; the rule tags are recomputed from the rules that match now.
        var tags = current.Tags.Where(t => t.Source != TagSource.Rule).ToDictionary(t => t.TagId);
        foreach (var rule in matches)
        {
            foreach (var tagId in rule.Actions.TagIds)
            {
                if (context.ActiveTags.Contains(tagId) && !tags.ContainsKey(tagId))
                {
                    tags[tagId] = new TagState(tagId, TagSource.Rule, rule.Id);
                }
            }
        }

        return [.. tags.Values.OrderBy(t => t.TagId)];
    }
}
