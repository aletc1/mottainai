using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Connectors;

public sealed record ListConnectors : IRequest<ListConnectors, ValueTask<IReadOnlyList<ConnectorDto>>>;
