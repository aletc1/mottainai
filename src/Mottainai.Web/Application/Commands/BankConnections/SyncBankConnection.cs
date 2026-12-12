using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>"Sync now": an incremental import of one connection (from a week before its last booked movement), with the PSU headers of the person who pressed the button.</summary>
public sealed record SyncBankConnection(Guid ConnectionId) : IRequest<SyncBankConnection, ValueTask<Result<SyncRunSummaryDto>>>;
