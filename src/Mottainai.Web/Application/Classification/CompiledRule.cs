namespace Mottainai.Web.Application.Classification;

/// <summary>A rule ready to run: its conditions compiled into one predicate (regular expressions built once) and its actions typed.</summary>
public sealed record CompiledRule(Guid Id, int Version, string Name, int Priority, RulePredicate Matches, RuleActions Actions);
