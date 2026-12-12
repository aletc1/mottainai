using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Connectors;

public sealed record CreateConnector(string Name, int? Capacity) : IRequest<CreateConnector, ValueTask<Result<ConnectorDto>>>;
