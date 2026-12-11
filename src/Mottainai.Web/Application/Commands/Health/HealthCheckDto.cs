namespace Mottainai.Web.Application.Commands.Health;

/// <summary>Result of one health check. Deliberately carries no description or exception text.</summary>
public sealed record HealthCheckDto(string Name, string Status);
