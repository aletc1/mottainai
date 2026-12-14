namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>A move in a list since the previous run. <c>Reason</c> is Score, Filter, Data or Params; <c>Detail</c> names the rule or says "sector-cap".</summary>
public sealed record FocusMovementDto(string Key, string Name, string Change, int? PreviousRank, int? NewRank, int? NewStage, string Reason, string? Detail);
