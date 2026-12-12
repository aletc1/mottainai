using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Connectors;

public sealed record GetConnectorSetup : IRequest<GetConnectorSetup, ValueTask<ConnectorSetupDto>>;
