using System.Text.Json.Serialization;

namespace Mottainai.Web.Application.Commands.Health;

/// <summary>Result of one health check. Deliberately carries no description or exception text.</summary>
public sealed record HealthCheckDto(string Name, string Status);

/// <summary>Overall health. Statuses only: connection details and error messages must never reach the response.</summary>
public sealed record HealthStatusDto(string Status, double TotalDurationMs, IReadOnlyList<HealthCheckDto> Checks)
{
    /// <summary>Derived convenience for callers; not part of the JSON contract.</summary>
    [JsonIgnore]
    public bool IsUnhealthy => Status == nameof(Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy);
}
