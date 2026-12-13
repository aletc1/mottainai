namespace Mottainai.MarketTools.Fundamentals;

/// <summary>What one fetch did. <c>Status</c> is 0 when the call never got an answer (network, timeout): that is "not measured", never "no".</summary>
internal sealed record FetchResult(string Path, long Bytes, TimeSpan Elapsed, bool FromCache, int Status)
{
    public bool Ok => Status is >= 200 and < 300;
}
