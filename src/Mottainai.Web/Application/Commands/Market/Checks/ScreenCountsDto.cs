namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>How many of the nine criteria of the initial screen are met, not met, without data or not applicable: they add up to nine. Only counts, never a grade.</summary>
public sealed record ScreenCountsDto(int Met, int NotMet, int NoData, int NotApplicable);
