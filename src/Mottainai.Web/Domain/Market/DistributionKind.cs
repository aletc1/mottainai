namespace Mottainai.Web.Domain.Market;

/// <summary>Whether a fund pays dividends out or reinvests them.</summary>
public enum DistributionKind
{
    Unknown,
    Distributing,
    Accumulating,
}
