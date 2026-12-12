using Microsoft.Extensions.Options;

namespace Mottainai.Web.Infrastructure.Banking.Import;

/// <summary>
/// The hosted service that keeps the import queue moving inside the web app (docs/decisions/0007-import-execution-model.md). It looks at the queue when something is enqueued and every poll interval,
/// so a run left behind by a restart or a crashed replica is picked up without anyone doing anything. The app keeps at least one replica (Quartz, S7, needs it too).
/// </summary>
public sealed partial class ImportWorker(ImportQueueProcessor processor, ImportSignal signal, IOptions<ImportOptions> options, ILogger<ImportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await processor.ProcessDueAsync(stoppingToken);
                await signal.WaitAsync(options.Value.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // A failure of the loop itself (the database is down): log its type, wait, try again.
                LogLoopFailed(logger, exception.GetType().Name);
                await Task.Delay(options.Value.PollInterval, stoppingToken);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The import worker's loop failed ({ExceptionType})")]
    private static partial void LogLoopFailed(ILogger logger, string exceptionType);
}
