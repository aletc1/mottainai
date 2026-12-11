using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Health;

/// <summary>Query: runs every registered health check (including PostgreSQL connectivity).</summary>
public sealed record GetHealthStatus : IRequest<GetHealthStatus, ValueTask<HealthStatusDto>>;
