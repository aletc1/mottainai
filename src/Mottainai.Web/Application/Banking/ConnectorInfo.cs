namespace Mottainai.Web.Application.Banking;

/// <summary>The answer of <c>GET /application</c>: whether the connector is usable and what it is registered for.</summary>
public sealed record ConnectorInfo(bool Active, string? Environment, IReadOnlyList<string> RedirectUrls, IReadOnlyList<string> Countries);
