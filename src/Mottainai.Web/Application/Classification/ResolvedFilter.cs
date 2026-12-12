namespace Mottainai.Web.Application.Classification;

/// <summary>A <see cref="TransactionFilter"/> with its tree nodes turned into the ids of their subtrees, ready to apply to a query.</summary>
public sealed record ResolvedFilter(TransactionFilter Filter, IReadOnlySet<Guid>? CategoryIds, IReadOnlySet<Guid>? TagIds, IReadOnlySet<Guid>? UncategorisedIds);
