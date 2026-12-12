using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>The connection page: its accounts (with who holds them and where each is imported from) and its latest runs with the result per account. The screen polls it while an import runs.</summary>
public sealed record GetBankConnection(Guid ConnectionId) : IRequest<GetBankConnection, ValueTask<Result<BankConnectionDetailDto>>>;
