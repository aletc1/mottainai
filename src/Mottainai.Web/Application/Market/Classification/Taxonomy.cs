using System.Text.Json;

namespace Mottainai.Web.Application.Market.Classification;

public sealed record TaxonomySector(string Code, string Es, string En);

/// <summary><c>Funnel</c> is <c>included</c>, or <c>excluded-financial</c> / <c>excluded-reit</c>: the groups the ranking leaves out because other metrics suit them.</summary>
public sealed record TaxonomyIndustry(string Code, string Sector, string Es, string En, string Funnel);

/// <summary>
/// The application's own taxonomy: 11 sectors and 63 industries, the same for every region so that "Health" means the same in Europe and the US (INV-3). Embedded reference data; nothing edits it
/// at run time, and a classification stores its keys, never its names.
/// </summary>
public sealed class Taxonomy
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Dictionary<string, TaxonomySector> _sectors;
    private readonly Dictionary<string, TaxonomyIndustry> _industries;

    private Taxonomy(IReadOnlyList<TaxonomySector> sectors, IReadOnlyList<TaxonomyIndustry> industries)
    {
        Sectors = sectors;
        Industries = industries;
        _sectors = sectors.ToDictionary(s => s.Code, StringComparer.Ordinal);
        _industries = industries.ToDictionary(i => i.Code, StringComparer.Ordinal);
    }

    public static Taxonomy Current { get; } = Load();

    public IReadOnlyList<TaxonomySector> Sectors { get; }

    public IReadOnlyList<TaxonomyIndustry> Industries { get; }

    public bool IsSector(string? key) => key is not null && _sectors.ContainsKey(key);

    public bool IsIndustry(string? key) => key is not null && _industries.ContainsKey(key);

    public TaxonomySector? Sector(string? key) => key is not null && _sectors.TryGetValue(key, out var s) ? s : null;

    public TaxonomyIndustry? Industry(string? key) => key is not null && _industries.TryGetValue(key, out var i) ? i : null;

    public string SectorOf(string industryKey) => _industries[industryKey].Sector;

    /// <summary>
    /// Whether the ranking leaves the company out for what it is: a bank, an insurer, another financial or a REIT. Only a financial sector with no industry is also excluded (every financial industry
    /// of the taxonomy is); a real-estate sector with no industry is not, because it cannot be told from a property developer.
    /// </summary>
    public bool IsExcludedFromFunnel(string? sectorKey, string? industryKey) =>
        industryKey is not null && _industries.TryGetValue(industryKey, out var industry) ? industry.Funnel != "included" : sectorKey == "financials";

    private static Taxonomy Load()
    {
        using var stream = typeof(Taxonomy).Assembly.GetManifestResourceStream("market-taxonomy.json") ?? throw new InvalidOperationException("market-taxonomy.json is not embedded.");
        var file = JsonSerializer.Deserialize<TaxonomyFile>(stream, Json) ?? throw new InvalidOperationException("market-taxonomy.json is empty.");

        return new Taxonomy(file.Sectors, file.Industries);
    }

    private sealed record TaxonomyFile(List<TaxonomySector> Sectors, List<TaxonomyIndustry> Industries);
}
