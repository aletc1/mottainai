using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// Daily housekeeping of the OAuth tables, run inside the web app (no Quartz): dynamic clients that registered more than the retention period ago and never got a
/// connection (an unauthenticated endpoint creates them for anyone, so they must not pile up), and OpenIddict's own expired tokens and authorisations. Safe on two
/// replicas: both may run it and what one deletes the other skips.
/// </summary>
public sealed partial class McpClientPruneService(IServiceScopeFactory scopes, IOptions<McpOptions> options, TimeProvider clock, ILogger<McpClientPruneService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The app is redeployed far more often than daily, so a timer that only fires after 24 hours would never prune: run once shortly after start-up, then daily.
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30), clock, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromDays(1), clock);
        do
        {
            try
            {
                var removed = await PruneAsync(clock.GetUtcNow(), stoppingToken);
                LogPruned(logger, removed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(logger, ex.GetType().Name);
            }
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "MCP client prune removed {Removed} unused dynamic clients")]
    private static partial void LogPruned(ILogger logger, int removed);

    [LoggerMessage(Level = LogLevel.Warning, Message = "MCP client prune failed ({ExceptionType}); it runs again in a day")]
    private static partial void LogFailed(ILogger logger, string exceptionType);

    public async Task<int> PruneAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var threshold = now - TimeSpan.FromDays(options.Value.DynamicClientRetentionDays);
        await using var scope = scopes.CreateAsyncScope();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var authorizations = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();

        // Read everything first, then query and delete: a second command cannot run while the reader of the listing is still open, and deleting while
        // paging would skip rows. A family app has a handful of clients, so holding them is cheap.
        var all = new List<object>();
        await foreach (var application in applications.ListAsync(count: null, offset: null, cancellationToken))
        {
            all.Add(application);
        }

        var stale = new List<object>();
        foreach (var application in all)
        {
            var properties = await applications.GetPropertiesAsync(application, cancellationToken);
            if (!McpDynamicClients.IsDynamic(properties) || McpDynamicClients.ReadTime(properties, McpDynamicClients.CreatedAtProperty) is not { } created || created >= threshold)
            {
                continue;
            }

            var id = await applications.GetIdAsync(application, cancellationToken);
            if (id is not null && !await authorizations.FindByApplicationIdAsync(id, cancellationToken).AnyAsync(cancellationToken))
            {
                stale.Add(application);
            }
        }

        var removed = 0;
        foreach (var application in stale)
        {
            try
            {
                await applications.DeleteAsync(application, cancellationToken);
                removed++;
            }
            catch (OpenIddictExceptions.ConcurrencyException)
            {
                // The other replica got it first.
            }
        }

        await authorizations.PruneAsync(threshold, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>().PruneAsync(threshold, cancellationToken);
        return removed;
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken cancellationToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
