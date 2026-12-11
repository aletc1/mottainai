using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Mottainai.Web.Application.Commands.Health;

public sealed class GetHealthStatusHandler(HealthCheckService healthCheckService)
    : IRequestHandler<GetHealthStatus, ValueTask<HealthStatusDto>>
{
    public async ValueTask<HealthStatusDto> Handle(GetHealthStatus request, CancellationToken cancellationToken)
    {
        var report = await healthCheckService.CheckHealthAsync(cancellationToken);

        var checks = report.Entries
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => new HealthCheckDto(entry.Key, entry.Value.Status.ToString()))
            .ToList();

        return new HealthStatusDto(report.Status.ToString(), report.TotalDuration.TotalMilliseconds, checks);
    }
}
