namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>The risk-free reference an administrator set: a fraction (0.025 is 2.5 %), its label and the date it is from.</summary>
public sealed record CheckReferenceDto(decimal Rate, string Label, DateOnly AsOf);
