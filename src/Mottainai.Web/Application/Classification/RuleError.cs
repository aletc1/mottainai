namespace Mottainai.Web.Application.Classification;

/// <summary>What is wrong in a rule document: the JSON location of the node (<c>/conditions/all/1/op</c>) and a stable code. Never the value that was wrong: it can be a counterparty or an IBAN.</summary>
public sealed record RuleError(string Location, string Code);
