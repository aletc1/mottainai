using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Application.Commands.Connectors;

public sealed class GetConnectorSetupHandler(IBankingSettings settings) : IRequestHandler<GetConnectorSetup, ValueTask<ConnectorSetupDto>>
{
    public ValueTask<ConnectorSetupDto> Handle(GetConnectorSetup request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(new ConnectorSetupDto(settings.RedirectUrls, settings.DefaultConnectorCapacity, settings.AllowSandboxConnectors));
}
