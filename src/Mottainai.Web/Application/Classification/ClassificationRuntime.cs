namespace Mottainai.Web.Application.Classification;

/// <summary>What a classification run needs, loaded once: the enabled rules compiled and sorted (priority, then id), the family's context and its category tree for names.</summary>
public sealed record ClassificationRuntime(IReadOnlyList<CompiledRule> Rules, ClassificationContext Context, TreeIndex Categories, TreeIndex Tags, IReadOnlyList<Guid> InvalidRuleIds);
