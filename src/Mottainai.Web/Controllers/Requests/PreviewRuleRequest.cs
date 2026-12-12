using System.Text.Json;

namespace Mottainai.Web.Controllers.Requests;

/// <summary>A rule to preview: <c>ruleId</c> names the rule it would replace (an edit), or is null for a new one.</summary>
public sealed record PreviewRuleRequest(Guid? RuleId, string Name, int Priority, bool Enabled, JsonElement Conditions, JsonElement Actions);
