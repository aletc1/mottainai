using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Mottainai.Web.Application.Commands.Health;

namespace Mottainai.UnitTests.Application.Commands.Health;

public class GetHealthStatusHandlerTests
{
    [Fact]
    public async Task Handle_WhenAllChecksPass_ReturnsHealthy()
    {
        var handler = CreateHandler(services => services
            .AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy())
            .AddCheck("db", () => HealthCheckResult.Healthy()));

        var result = await handler.Handle(new GetHealthStatus(), CancellationToken.None);

        result.Status.ShouldBe("Healthy");
        result.IsUnhealthy.ShouldBeFalse();
        result.Checks.Select(c => c.Name).ShouldBe(["db", "self"]);
        result.Checks.ShouldAllBe(c => c.Status == "Healthy");
    }

    [Fact]
    public async Task Handle_WhenACheckFails_ReturnsUnhealthyWithoutLeakingDetails()
    {
        var handler = CreateHandler(services => services
            .AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy())
            .AddCheck("db", () => HealthCheckResult.Unhealthy(
                "Host=db;Password=top-secret",
                new InvalidOperationException("connection string Password=top-secret"))));

        var result = await handler.Handle(new GetHealthStatus(), CancellationToken.None);

        result.Status.ShouldBe("Unhealthy");
        result.IsUnhealthy.ShouldBeTrue();
        result.Checks.Single(c => c.Name == "db").Status.ShouldBe("Unhealthy");
        result.ToString().ShouldNotContain("top-secret");
    }

    [Fact]
    public async Task Handle_WhenACheckIsDegraded_IsNotConsideredUnhealthy()
    {
        var handler = CreateHandler(services => services
            .AddHealthChecks()
            .AddCheck("slow", () => HealthCheckResult.Degraded()));

        var result = await handler.Handle(new GetHealthStatus(), CancellationToken.None);

        result.Status.ShouldBe("Degraded");
        result.IsUnhealthy.ShouldBeFalse();
    }

    private static GetHealthStatusHandler CreateHandler(Action<IServiceCollection> configure)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        configure(services);
        var provider = services.BuildServiceProvider();

        return new GetHealthStatusHandler(provider.GetRequiredService<HealthCheckService>(), new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()));
    }
}
