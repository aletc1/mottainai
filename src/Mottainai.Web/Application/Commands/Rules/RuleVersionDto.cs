using System.Text.Json;

namespace Mottainai.Web.Application.Commands.Rules;

public sealed record RuleVersionDto(int Version, string Name, int Priority, bool Enabled, JsonElement Conditions, JsonElement Actions, DateTimeOffset CreatedAt);
