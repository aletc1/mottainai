using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mottainai.SpikeTools;

/// <summary>
/// Local-only secrets of the anonymiser: the key that makes fake ids stable (and not reversible) and the user's own names.
/// Stored in <c>.spike-data/private-terms.json</c>, which is git-ignored and never printed.
/// </summary>
public sealed class PrivateTerms
{
    private PrivateTerms(string salt, IReadOnlyList<string> ownNames)
    {
        Salt = salt;
        OwnNames = ownNames;
    }

    public string Salt { get; }

    /// <summary>Normalised (upper case, no accents) names and name parts to mask wherever they appear.</summary>
    public IReadOnlyList<string> OwnNames { get; }

    public static PrivateTerms Load(string dataPath)
    {
        Directory.CreateDirectory(dataPath);
        // dataPath is the developer's own --data argument on their own machine (local tool).
        var path = Path.Combine(dataPath, "private-terms.json");
        JsonObject root;
        if (File.Exists(path))
        {
            root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();  // nosemgrep: csharp.lang.security.filesystem.unsafe-path-combine.unsafe-path-combine
        }
        else
        {
            root = new JsonObject { ["salt"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), ["own_names"] = new JsonArray() };
            File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));  // nosemgrep: csharp.lang.security.filesystem.unsafe-path-combine.unsafe-path-combine
        }

        var names = (root["own_names"]?.AsArray() ?? []).Select(n => n?.GetValue<string>()).OfType<string>()
            .Where(n => n.Length >= 3).Select(TextNormaliser.Normalise).ToList();

        return new PrivateTerms(root["salt"]!.GetValue<string>(), names);
    }

    /// <summary>Adds names found in the dumps themselves (account holder names), without persisting them.</summary>
    public PrivateTerms With(IEnumerable<string> discoveredNames) =>
        new(Salt, OwnNames.Concat(discoveredNames.Where(n => n.Length >= 3).Select(TextNormaliser.Normalise)).Distinct(StringComparer.Ordinal).ToList());

    public static PrivateTerms ForTests(string salt, params string[] ownNames) => new(salt, ownNames.Select(TextNormaliser.Normalise).ToList());
}
