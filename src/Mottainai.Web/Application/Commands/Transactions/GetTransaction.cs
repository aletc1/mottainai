using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Transactions;

/// <summary>The detail drawer: every mapped field of one movement. Never the raw payload.</summary>
public sealed record GetTransaction(Guid TransactionId) : IRequest<GetTransaction, ValueTask<Result<TransactionDetailDto>>>;
