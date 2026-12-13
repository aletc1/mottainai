namespace Mottainai.MarketTools;

internal sealed class CoverageRow(SampleAsset asset)
{
    public SampleAsset Asset { get; } = asset;

    public string? Symbol { get; set; }

    public bool HasQuote { get; set; }

    public bool HasHistory1Y { get; set; }

    /// <summary>Null when it was not measured (no key) or does not apply to the type.</summary>
    public bool? HasProfile { get; set; }

    public bool HasDescription { get; set; }

    public string? DisplayTicker { get; set; }

    public List<string> Errors { get; } = [];
}
