using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Application.Commands.Admin;

public sealed class RunConnectorKeyDiagnosticHandler(IConnectorKeyDiagnostics diagnostics)
    : IRequestHandler<RunConnectorKeyDiagnostic, ValueTask<ConnectorKeyDiagnosticResult>>
{
    public async ValueTask<ConnectorKeyDiagnosticResult> Handle(RunConnectorKeyDiagnostic request, CancellationToken cancellationToken) =>
        await diagnostics.RunAsync(cancellationToken);
}
