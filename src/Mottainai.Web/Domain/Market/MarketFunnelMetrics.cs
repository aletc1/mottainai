namespace Mottainai.Web.Domain.Market;

/// <summary>The inputs of an evaluation (each figure with its fiscal year, currency, source and fetch time), kept for the last runs only: the rank stays, the explanation is dropped after the retention window.</summary>
public sealed class MarketFunnelMetrics
{
    public Guid RunId { get; set; }

    public Guid InstrumentId { get; set; }

    public required string Metrics { get; set; }
}
