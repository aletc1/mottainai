namespace Mottainai.Web.Controllers.Requests;

/// <summary>The risk-free reference: a fraction (0.025 is 2.5 %), its label and the date it is from.</summary>
public sealed record SetCheckReferenceRequest(decimal Rate, string? Label, DateOnly AsOf);
