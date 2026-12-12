using System.Text.Json;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Classification;

/// <summary>One seed rule: it names a category by its stable key (the id is the family's own) and carries the conditions as the JSON of the rule language.</summary>
public sealed record SeedRuleTemplate(string Key, string Name, int Priority, string CategoryKey, MovementType? MovementType, JsonElement Conditions);
