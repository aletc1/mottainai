using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Mottainai.Web.Application.Commands.Health;

/// <summary>
/// The result is kept for a few seconds: the endpoint is anonymous and runs the database check, so a flood costs one check per window instead of one per request. It is a cache and
/// not a rate limit on purpose: the container's own probes share an address with anybody reaching the origin directly, and a limit could make the replica unready.
/// </summary>
public sealed class GetHealthStatusHandler(HealthCheckService healthCheckService, IMemoryCache cache)
    : IRequestHandler<GetHealthStatus, ValueTask<HealthStatusDto>>
{
    private const string CacheKey = "health-status";

    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(5);

    public async ValueTask<HealthStatusDto> Handle(GetHealthStatus request, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(CacheKey, out HealthStatusDto? cached) && cached is not null)
        {
            return cached;
        }

        var report = await healthCheckService.CheckHealthAsync(cancellationToken);

        var checks = report.Entries
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => new HealthCheckDto(entry.Key, entry.Value.Status.ToString()))
            .ToList();

        var status = new HealthStatusDto(report.Status.ToString(), report.TotalDuration.TotalMilliseconds, checks);
        cache.Set(CacheKey, status, Lifetime);
        return status;
    }
}
