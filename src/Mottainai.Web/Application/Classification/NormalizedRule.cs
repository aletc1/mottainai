namespace Mottainai.Web.Application.Classification;

/// <summary>A rule draft ready to store: the IBAN hashed, the category and tag paths turned into ids. Errors, if any, say what to fix.</summary>
public sealed record NormalizedRule(string Conditions, string Actions, IReadOnlyList<RuleError> Errors);
