namespace Mottainai.Web.Application.Classification;

/// <summary>The result of reading an actions document: the typed actions when it is valid, the errors when it is not.</summary>
public sealed record ParsedActions(RuleActions? Actions, IReadOnlyList<RuleError> Errors);
