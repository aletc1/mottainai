using Microsoft.Extensions.Options;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>The hosted service that runs queued refresh runs inside the web app, like the import worker (no separate job: <c>ca-web</c> keeps at least one replica). <c>Market:WorkerEnabled=false</c> turns it off.</summary>
public sealed partial class MarketRefreshWorker(MarketRefreshProcessor processor, MarketRefreshSignal signal, IOptions<MarketOptions> options, ILogger<MarketRefreshWorker> logger) : BackgroundService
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
                LogLoopFailed(logger, exception.GetType().Name);
                await Task.Delay(options.Value.PollInterval, stoppingToken);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The market worker's loop failed ({ExceptionType})")]
    private static partial void LogLoopFailed(ILogger logger, string exceptionType);
}
