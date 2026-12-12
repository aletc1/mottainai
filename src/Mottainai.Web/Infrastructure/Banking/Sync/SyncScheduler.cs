using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.Banking.Import;

namespace Mottainai.Web.Infrastructure.Banking.Sync;

/// <summary>The hosted service that looks at the schedule every poll interval. All the work is in <see cref="SyncWindowService"/>; this only keeps it ticking and survives its failures.</summary>
public sealed partial class SyncScheduler(SyncWindowService windows, IOptions<ImportOptions> import, ILogger<SyncScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await windows.TickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // A failure of the tick itself (the database is down): log its type and try again at the next one.
                LogTickFailed(logger, exception.GetType().Name);
            }

            try
            {
                await Task.Delay(import.Value.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The sync scheduler's tick failed ({ExceptionType})")]
    private static partial void LogTickFailed(ILogger logger, string exceptionType);
}
