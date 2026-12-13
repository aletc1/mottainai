using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.ChangeSets;

/// <summary>The change sets that touched one movement, newest first (the provenance of its category and tags). At most 20: this is for "why is it classified like this", not an audit export. Read-only.</summary>
public sealed record ListTransactionChangeSets(Guid TransactionId) : IRequest<ListTransactionChangeSets, ValueTask<Result<IReadOnlyList<TransactionChangeSetDto>>>>;
