namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>The counts a run stores: companies per stage and region, and per dropped rule and region.</summary>
public sealed record FunnelCounts(SortedDictionary<string, SortedDictionary<string, int>> Stages, SortedDictionary<string, SortedDictionary<string, int>> Dropped);
