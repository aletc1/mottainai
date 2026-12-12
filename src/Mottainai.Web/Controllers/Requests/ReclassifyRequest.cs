namespace Mottainai.Web.Controllers.Requests;

/// <summary>Movements by <c>transactionIds</c> or by <c>filter</c> (exactly one) and what to decide for them.</summary>
public sealed record ReclassifyRequest(IReadOnlyList<Guid>? TransactionIds, TransactionFilterRequest? Filter, ManualChangeRequest Change);
