namespace Mottainai.Web.Application.Market.Checks;

/// <summary>The risk-free reference an administrator sets (for example the 12-month Treasury bill yield), with its label and the date it is from.</summary>
public sealed record CheckReference(Guid Id, decimal Rate, string Label, DateOnly AsOf);
