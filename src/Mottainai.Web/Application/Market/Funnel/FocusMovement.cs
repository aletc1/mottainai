namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>One company's move in a list: from which rank, to which (an exit has the new rank only when it is still scored), the stage it stopped at when it fell out of the screen, and why.</summary>
public sealed record FocusMovement(Guid InstrumentId, FocusChange Change, int? PreviousRank, int? NewRank, int? NewStage, FocusReason Reason, string? Detail);
