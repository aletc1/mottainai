using System.Text.Json;

namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>A rule as the screens show it. <c>Conditions</c> and <c>Actions</c> are the stored JSON documents (the IBAN of a condition is its hash and masked form).</summary>
public sealed record RuleDto(Guid Id, string Name, int Priority, bool Enabled, bool IsSystem, int Version, string? SeedKey, JsonElement Conditions, JsonElement Actions, DateTimeOffset UpdatedAt);
