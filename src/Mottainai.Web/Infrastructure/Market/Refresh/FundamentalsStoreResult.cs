namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>What a store of one instrument's fundamentals did: years added, years replaced by a newer statement of the same year, years seen again unchanged.</summary>
public sealed record FundamentalsStoreResult(int Added, int Superseded, int Confirmed);
