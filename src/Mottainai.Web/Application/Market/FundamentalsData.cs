namespace Mottainai.Web.Application.Market;

/// <summary>What a source answered for one symbol: its annual years and the snapshot of the company.</summary>
public sealed record FundamentalsData(string Source, IReadOnlyList<FundamentalsYear> Years, FundamentalsSnapshot Snapshot);
