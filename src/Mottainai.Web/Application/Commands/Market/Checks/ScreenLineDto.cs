namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>One criterion of the initial screen: its outcome (<c>Met</c>, <c>NotMet</c>, <c>NoData</c>, <c>NotApplicable</c>), the reason when there is no data, and the figures (the threshold included) and labels the page writes the sentence from.</summary>
public sealed record ScreenLineDto(string Key, string Outcome, string? Reason, IReadOnlyDictionary<string, decimal> Figures, IReadOnlyDictionary<string, string> Labels);
