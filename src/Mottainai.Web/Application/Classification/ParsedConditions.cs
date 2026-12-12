namespace Mottainai.Web.Application.Classification;

/// <summary>The result of reading a conditions document: a predicate when it is valid, the errors when it is not.</summary>
public sealed record ParsedConditions(RulePredicate? Predicate, IReadOnlyList<RuleError> Errors);
