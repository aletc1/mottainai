namespace Mottainai.Web.Application.Commands.Connectors;

/// <summary>What the wizard shows for the Enable Banking Control Panel: the exact redirect URLs to register.</summary>
public sealed record ConnectorSetupDto(IReadOnlyList<string> RedirectUrls, int DefaultCapacity, bool SandboxAllowed);
