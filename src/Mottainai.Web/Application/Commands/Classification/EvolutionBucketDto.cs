namespace Mottainai.Web.Application.Commands.Classification;

/// <summary>One month or year of an evolution. <c>Partial</c> says the period is not fully covered: the history starts inside it, it is still running, or the requested range cuts it.</summary>
public sealed record EvolutionBucketDto(string Period, DateOnly Start, DateOnly End, bool Partial, IReadOnlyList<AmountTotalDto> Totals, IReadOnlyList<BreakdownItemDto> Breakdown);
