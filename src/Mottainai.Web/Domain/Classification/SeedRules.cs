using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mottainai.Web.Domain.Classification;

/// <summary>
/// The Spanish seed rules that come with every family (<c>rules.es.json</c>, embedded): supermarkets, utilities, telecoms, insurers, tax office, council, traffic authority, social
/// security, payroll, card settlements and transfers between the family's own accounts. They are priority 1000 and up, so rules a person writes (100 by default) go first, and the family
/// may edit or disable any of them.
/// </summary>
public static class SeedRules
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly Lazy<IReadOnlyList<SeedRuleTemplate>> Loaded = new(Load);

    public static IReadOnlyList<SeedRuleTemplate> All => Loaded.Value;

    private static IReadOnlyList<SeedRuleTemplate> Load()
    {
        using var stream = typeof(SeedRules).Assembly.GetManifestResourceStream("rules.es.json")
            ?? throw new InvalidOperationException("The seed rules are not embedded.");
        var file = JsonSerializer.Deserialize<SeedFile>(stream, Json) ?? throw new InvalidOperationException("The seed rules are empty.");

        return file.Rules;
    }

    private sealed record SeedFile(IReadOnlyList<SeedRuleTemplate> Rules);
}
