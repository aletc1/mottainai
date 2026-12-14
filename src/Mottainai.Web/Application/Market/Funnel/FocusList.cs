namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// A list of the focus: <c>Items</c> are the top of the scope (as many as the focus size). <c>Ranks</c> give the rank in the scope of every scored company that is not removed by the per-sector cap, and
/// <c>UncappedRanks</c> the rank without the cap, so a company that fell out only because of the cap can be told from one whose score fell.
/// </summary>
public sealed record FocusList(IReadOnlyList<FocusItem> Items, IReadOnlyDictionary<Guid, int> Ranks, IReadOnlyDictionary<Guid, int> UncappedRanks);
