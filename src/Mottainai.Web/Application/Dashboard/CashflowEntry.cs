using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Dashboard;

/// <summary>What the dashboard needs to know about one category: its bucket, the nature that applies to it, and the root it rolls up to (null root is the merged "uncategorised" part).</summary>
public sealed record CashflowEntry(CashflowBucket Bucket, CategoryNature? Nature, Guid? RootId);
