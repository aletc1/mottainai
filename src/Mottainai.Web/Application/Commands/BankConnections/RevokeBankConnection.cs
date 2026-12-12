using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>Ends a connection at the bank (<c>DELETE /sessions</c>) and marks it revoked. The imported data stays.</summary>
public sealed record RevokeBankConnection(Guid ConnectionId) : IRequest<RevokeBankConnection, ValueTask<Result>>;
