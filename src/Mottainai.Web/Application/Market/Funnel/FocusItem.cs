namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>A company's place in a list: its rank in the scope and its global rank.</summary>
public sealed record FocusItem(Guid InstrumentId, int ScopeRank, int GlobalRank);
