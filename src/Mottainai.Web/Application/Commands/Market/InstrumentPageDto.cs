namespace Mottainai.Web.Application.Commands.Market;

/// <summary><c>Counts</c> follow the search text and the derivatives filter, not the type, so the chips always add up to <c>all</c>.</summary>
public sealed record InstrumentPageDto(IReadOnlyList<InstrumentSummaryDto> Items, int Total, IReadOnlyDictionary<string, int> Counts);
