namespace Mottainai.Web.Application.Classification;

/// <summary>
/// The diff a draft shows before anyone applies it: how many movements change, the total of each category before and after (per currency: amounts of different currencies are never added),
/// how many tags are added and removed, how many movement types change, and a sample. Ids, counts and amounts only; no descriptions.
/// </summary>
public sealed record ChangeSetSummary(int Items, IReadOnlyList<CategoryDiff> Categories, IReadOnlyList<TagDiff> Tags, int MovementTypeChanges, IReadOnlyList<Guid> Sample);

/// <summary>A category's movements in a change set: how many and how much it held before (<c>BeforeCount</c>) and would hold after. A null category is "uncategorised".</summary>
public sealed record CategoryDiff(Guid? CategoryId, string Currency, int BeforeCount, int AfterCount, decimal BeforeTotal, decimal AfterTotal);

public sealed record TagDiff(Guid TagId, int Added, int Removed);
