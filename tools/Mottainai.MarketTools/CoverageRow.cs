namespace Mottainai.MarketTools;

internal sealed class CoverageRow(SampleAsset asset)
{
    public SampleAsset Asset { get; } = asset;

    public string? Symbol { get; set; }

    public bool HasQuote { get; set; }

    /// <summary>Null when the source refused (rate limit and so on): that is "not measured", never "no".</summary>
    public bool? HasHistory1Y { get; set; }

    public int Bars { get; set; }

    /// <summary>Null when it was not measured (no key) or does not apply to the type.</summary>
    public bool? HasProfile { get; set; }

    /// <summary>Null when the source refused.</summary>
    public bool? HasDescription { get; set; }

    public string? DisplayTicker { get; set; }

    private readonly List<string> _errors = [];

    public IReadOnlyList<string> Errors => _errors;

    // The sources run in parallel and each adds its own errors.
    public void AddError(string error)
    {
        lock (_errors)
        {
            _errors.Add(error);
        }
    }
}
