namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>The counts of a stock's checks, overall and per question (<c>expensive|business|debt|risk|data</c>).</summary>
public sealed record CheckSummaryDto(CheckCountsDto Total, IReadOnlyDictionary<string, CheckCountsDto> PerQuestion);
