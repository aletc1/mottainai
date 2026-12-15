namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>One check of a stock: the question it answers (<c>expensive|business|debt|risk|data</c>), its level (<c>Ok|Warn|Alert|Info|NoData|NotApplicable</c>), why when there is no figure, and the facts the sentence is made of (figures with their thresholds, dates, sources, notes). No text: the page writes the sentence.</summary>
public sealed record CheckLineDto(
    string Key,
    string Question,
    string Level,
    string? Reason,
    IReadOnlyDictionary<string, decimal> Figures,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<string> Notes);
