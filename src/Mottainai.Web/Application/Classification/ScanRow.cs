namespace Mottainai.Web.Application.Classification;

/// <summary>A movement as the engine reads it (what the conditions look at) with its classification today. <c>Booked</c> is false for a pending one.</summary>
public sealed record ScanRow(RuleInput Input, ClassificationState State, bool Booked = true);
