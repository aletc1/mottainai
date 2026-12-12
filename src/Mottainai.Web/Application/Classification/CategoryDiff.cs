namespace Mottainai.Web.Application.Classification;

/// <summary>A category's movements in a change set: how many and how much it held before (<c>BeforeCount</c>) and would hold after. A null category is "uncategorised".</summary>
public sealed record CategoryDiff(Guid? CategoryId, string Currency, int BeforeCount, int AfterCount, decimal BeforeTotal, decimal AfterTotal);
