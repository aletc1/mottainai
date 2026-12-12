using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed record ListBankConnections : IRequest<ListBankConnections, ValueTask<IReadOnlyList<BankConnectionDto>>>;
