using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Application.Commands.Admin;

/// <summary>TEMPORARY (S5): the platform administrator checks key creation and signing in Azure. Removed after it has been run once.</summary>
public sealed record RunConnectorKeyDiagnostic : IRequest<RunConnectorKeyDiagnostic, ValueTask<ConnectorKeyDiagnosticResult>>;
