using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Classification;

/// <summary>What the classifier decided: the keys, where they came from, and the source's own labels.</summary>
public sealed record ClassificationResult(string SectorKey, string? IndustryKey, ClassificationOrigin Origin, string? SourceLabel);
