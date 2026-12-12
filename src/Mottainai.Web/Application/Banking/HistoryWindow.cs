namespace Mottainai.Web.Application.Banking;

/// <summary>One rung of <see cref="HistoryLadder"/>: an explicit <c>date_from</c> and the label stored as the history depth obtained.</summary>
public sealed record HistoryWindow(string Label, DateOnly DateFrom);
