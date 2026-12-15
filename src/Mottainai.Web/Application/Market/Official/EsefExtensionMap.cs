using System.Text.Json;

namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// The hand-kept map of an issuer's own concepts (embedded <c>esef-extension-map.json</c>): a report whose operating result, revenue or capex is an extension concept is read through the
/// concept a person named for that issuer's LEI, never through one guessed from its name.
/// </summary>
public sealed class EsefExtensionMap
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ILookup<string, (string Figure, string Concept)> _byLei;

    private EsefExtensionMap(IEnumerable<Entry> entries) =>
        _byLei = entries.Where(e => e.Lei.Length > 0 && e.Figure.Length > 0 && e.Concept.Contains(':', StringComparison.Ordinal))
            .ToLookup(e => e.Lei.Trim().ToUpperInvariant(), e => (e.Figure, e.Concept), StringComparer.Ordinal);

    public static EsefExtensionMap Current { get; } = LoadEmbedded();

    public static EsefExtensionMap Parse(Stream json) =>
        new(JsonSerializer.Deserialize<File>(json, Json)?.Entries ?? throw new InvalidOperationException("esef-extension-map.json is empty."));

    /// <summary>The figure and concept pairs named for an issuer (none for most).</summary>
    public IReadOnlyList<(string Figure, string Concept)> For(string lei) => [.. _byLei[lei.Trim().ToUpperInvariant()]];

    private static EsefExtensionMap LoadEmbedded()
    {
        using var stream = typeof(EsefExtensionMap).Assembly.GetManifestResourceStream("esef-extension-map.json") ?? throw new InvalidOperationException("esef-extension-map.json is not embedded.");

        return Parse(stream);
    }

    private sealed record File(List<Entry> Entries);

    private sealed record Entry(string Lei = "", string Figure = "", string Concept = "");
}
