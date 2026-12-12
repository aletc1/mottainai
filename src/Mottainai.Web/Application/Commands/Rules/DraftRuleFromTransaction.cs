using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>A rule prefilled from one movement, to start "create rule from this movement": it matches that movement's counterparty (and IBAN, when the bank gave one) and its sign.</summary>
public sealed record DraftRuleFromTransaction(Guid TransactionId) : IRequest<DraftRuleFromTransaction, ValueTask<Result<RuleDraftDto>>>;
