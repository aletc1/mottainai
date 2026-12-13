namespace Mottainai.Web.Application.Classification;

/// <summary>
/// A <see cref="TransactionFilter"/> with its tree nodes turned into the ids of their subtrees, ready to apply to a query. <paramref name="NatureIds"/> are the categories of the nature asked for;
/// <paramref name="NatureUncategorisedIds"/> is set only for the unassigned part, which also takes the uncategorised debits.
/// </summary>
public sealed record ResolvedFilter(
    TransactionFilter Filter,
    IReadOnlySet<Guid>? CategoryIds,
    IReadOnlySet<Guid>? TagIds,
    IReadOnlySet<Guid>? UncategorisedIds,
    IReadOnlySet<Guid>? NatureIds = null,
    IReadOnlySet<Guid>? NatureUncategorisedIds = null);
