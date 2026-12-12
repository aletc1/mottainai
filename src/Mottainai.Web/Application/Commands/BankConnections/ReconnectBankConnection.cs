using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>Authorises an existing connection again (the consent expired or is about to, or it was revoked) through the same connector and bank.</summary>
public sealed record ReconnectBankConnection(Guid ConnectionId) : IRequest<ReconnectBankConnection, ValueTask<Result<StartedConnectionDto>>>;
