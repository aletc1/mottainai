namespace Mottainai.Web.Application.Commands.Investment;

/// <summary>The small mark on an explorer card and in a search answer: the family has an analysis of this asset, saved on that date. <c>OutOfDate</c> follows <c>AnalysisFreshness</c>.</summary>
public sealed record AnalysisMarkDto(DateTimeOffset SavedAt, bool OutOfDate);
