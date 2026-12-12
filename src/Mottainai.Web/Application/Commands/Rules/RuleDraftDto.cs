using System.Text.Json;

namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>A rule prefilled from a movement ("create rule from this movement"): the conditions that would match it, and no actions yet, for the person to choose.</summary>
public sealed record RuleDraftDto(string Name, int Priority, JsonElement Conditions, JsonElement Actions);
