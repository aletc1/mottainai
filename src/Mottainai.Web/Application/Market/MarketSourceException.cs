namespace Mottainai.Web.Application.Market;

/// <summary>
/// A market data source could not answer. The text is the source name and a technical code (<c>rate-limited</c>, <c>unauthorised</c>, <c>source-unavailable</c>,
/// <c>not-found</c>, <c>not-configured</c>, <c>personal-use-disabled</c>, <c>consent-wall</c>, <c>schema-changed</c>, <c>network</c>): never a response body.
/// </summary>
public sealed class MarketSourceException(string source, string code) : Exception($"{source}: {code}")
{
    public string SourceName { get; } = source;

    public string Code { get; } = code;
}
