namespace Mottainai.Web.Application.Market.Official;

/// <summary>Where one figure of a year came from: the concept, its original unit, and flags (<c>inferred</c>, <c>derived</c>, <c>converted</c>, <c>depreciation-only</c>…). Stored as JSON beside the row.</summary>
public sealed record FigureNote(string? Concept, string? Unit, IReadOnlyList<string> Flags);
