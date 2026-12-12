using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed record ListAspsps(Guid ConnectorId, string Country) : IRequest<ListAspsps, ValueTask<Result<IReadOnlyList<AspspDto>>>>;
