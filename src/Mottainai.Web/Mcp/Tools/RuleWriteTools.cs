using System.ComponentModel;
using System.Text.Json;
using DispatchR;
using ModelContextProtocol.Server;
using Mottainai.Web.Application.Commands.Rules;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Mcp.Tools;

/// <summary>
/// Rules. Saving a rule makes it live for the next syncs at once (a sync only classifies movements nobody classified yet); what it would do to the existing history is a separate
/// DRAFT change set that the person applies or lets expire (ADR 0016).
/// </summary>
[McpServerToolType]
public sealed class RuleWriteTools(IMediator mediator, McpTreePaths paths)
{
    private const string Dsl = "Conditions: {\"all\":[...]} or {\"any\":[...]} of {field, op, value} (see preview_rule). Actions: {\"setCategoryPath\":\"Housekeeping/Taxes\",\"addTagPaths\":[\"Taxes/Social security\"],\"setMovementType\":\"Expense\"}; the nodes must exist.";

    [McpServerTool(Name = "create_rule", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [McpAccess(McpAccess.Write)]
    [Description("Saves a new rule, live for the next syncs at once, and proposes applying it to the existing history as a DRAFT change set (nothing in the history changes until apply_change_set). Use preview_rule first. If the rule is not valid nothing is saved and the error lists where and why. " + Dsl)]
    public async Task<object> CreateRule(
        [Description("A name for the rule (1 to 200 characters).")] string name,
        [Description("The conditions document.")] JsonElement conditions,
        [Description("The actions document.")] JsonElement actions,
        [Description("Lower runs first. Defaults to 100.")] int priority = 100,
        [Description("Whether the rule is active. Defaults to true.")] bool enabled = true,
        CancellationToken cancellationToken = default) =>
        await SaveAsync(null, name, priority, enabled, conditions, actions, cancellationToken);

    [McpServerTool(Name = "update_rule", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [McpAccess(McpAccess.Write)]
    [Description("Changes a rule (a new version): what you give replaces the stored value, the rest is kept. Live for the next syncs at once; returns a DRAFT change set for the history. Also how to re-enable a rule (enabled true). " + Dsl)]
    public async Task<object> UpdateRule(
        [Description("The rule id.")] Guid id,
        [Description("A new name.")] string? name = null,
        [Description("A new priority.")] int? priority = null,
        [Description("Enable or disable it.")] bool? enabled = null,
        [Description("New conditions (replaces them).")] JsonElement? conditions = null,
        [Description("New actions (replaces them).")] JsonElement? actions = null,
        CancellationToken cancellationToken = default)
    {
        var current = (await mediator.Send(new GetRule(id), cancellationToken)).Unwrap().Rule;
        if (current.IsSystem)
        {
            throw McpRefusals.Refuse("both-or-neither", "built-in rules cannot be edited here");
        }

        // The stored actions hold ids; saving takes the same paths the model writes, so an edit of only the name keeps them as they were.
        var keptActions = actions ?? JsonSerializer.SerializeToElement(await paths.ActionsWithPathsAsync(current.Actions, cancellationToken));
        return await SaveAsync(id, name ?? current.Name, priority ?? current.Priority, enabled ?? current.Enabled, conditions ?? current.Conditions, keptActions, cancellationToken);
    }

    [McpServerTool(Name = "disable_rule", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [McpAccess(McpAccess.Write)]
    [Description("Disables a rule (a new version). It stops applying to future syncs at once; returns a DRAFT change set that would revert what the rule classified in the history (applying it is up to the person). To enable it again use update_rule with enabled true.")]
    public async Task<object> DisableRule([Description("The rule id.")] Guid id, CancellationToken cancellationToken = default)
    {
        var rule = (await mediator.Send(new SetRuleEnabled(id, false, ChangeOrigin.Mcp), cancellationToken)).Unwrap();
        return await ResultAsync(rule, cancellationToken);
    }

    private async Task<object> SaveAsync(Guid? id, string name, int priority, bool enabled, JsonElement conditions, JsonElement actions, CancellationToken cancellationToken)
    {
        var saved = await mediator.Send(new SaveRule(id, name, priority, enabled, conditions, actions, ChangeOrigin.Mcp), cancellationToken);
        if (saved.Code == "invalid-rule")
        {
            var preview = (await mediator.Send(new PreviewRule(id, name, priority, enabled, conditions, actions, ChangeOrigin.Mcp), cancellationToken)).Unwrap();
            var where = string.Join("; ", preview.Errors.Take(10).Select(e => $"{e.Location}: {e.Code}"));
            throw McpRefusals.Refuse("invalid-rule", where.Length == 0 ? "no detail" : where);
        }

        return await ResultAsync(saved.Unwrap(), cancellationToken);
    }

    private async Task<object> ResultAsync(RuleDto rule, CancellationToken cancellationToken)
    {
        var shaped = await McpMapper.RuleAsync(rule, paths, cancellationToken);
        var proposed = await mediator.Send(new ProposeRuleApply(rule.Id, ChangeOrigin.Mcp), cancellationToken);
        if (proposed.IsSuccess)
        {
            return new { rule = shaped, draft = await McpDrafts.ShapeAsync(mediator, paths, proposed.Value!, cancellationToken), note = "The rule is saved and live for future syncs. The draft only decides whether it also reclassifies the existing history." };
        }

        // The rule is saved either way: say why there is no draft (nothing to change, or too many movements for one change set).
        return new { rule = shaped, draft = (object?)null, draftNote = McpRefusals.Describe(proposed.Code), note = "The rule is saved and live for future syncs." };
    }
}
