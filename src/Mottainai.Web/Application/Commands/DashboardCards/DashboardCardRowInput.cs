namespace Mottainai.Web.Application.Commands.DashboardCards;

/// <summary>
/// A row of a card as a person (or a model) writes it: a label and a saved filter, a category and/or a tag (each with its subtree). <paramref name="Sign"/> is <c>net</c> (or null), <c>debit</c> (money out) or <c>credit</c> (money in).
/// </summary>
public sealed record DashboardCardRowInput(string Label, Guid? CategoryId, Guid? TagId, string? Sign);
