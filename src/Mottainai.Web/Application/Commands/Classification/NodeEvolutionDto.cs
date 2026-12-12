namespace Mottainai.Web.Application.Commands.Classification;

/// <summary>A node's series by month or year, with the breakdown of each bucket by its direct children (for example Housekeeping = Salary + Taxes). Same semantics as <see cref="NodeSummaryDto"/>.</summary>
public sealed record NodeEvolutionDto(string Kind, Guid? NodeId, string Path, string Granularity, IReadOnlyList<EvolutionBucketDto> Buckets, bool ChildrenOverlap);
