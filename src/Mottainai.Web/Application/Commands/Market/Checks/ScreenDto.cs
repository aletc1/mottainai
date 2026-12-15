namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>The initial screen of a stock (INV-7b): the criteria and their counts, and when they were computed. It is information about the stock, not a verdict, and never an alert.</summary>
public sealed record ScreenDto(ScreenCountsDto Counts, IReadOnlyList<ScreenLineDto> Lines, DateTimeOffset ComputedAt);
