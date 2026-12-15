namespace Mottainai.Web.Application.Market.Official;

/// <summary>One XBRL concept that may carry a figure, in priority order, with the flag a row gets when this one (and not a better one) supplied the value.</summary>
public sealed record ConceptCandidate(string Concept, string? Flag);
