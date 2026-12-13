using Microsoft.Extensions.Options;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>The hosted service that plans windows each poll interval. It only queues runs (see <see cref="MarketRefreshService"/>); <c>Market:SchedulerEnabled=false</c> turns it off.</summary>
public sealed partial class MarketScheduler(MarketRefreshService service, IOptions<MarketOptions> options, ILogger<MarketScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await service.TickAsync(stoppingToken);
                await Task.Delay(options.Value.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogTickFailed(logger, exception.GetType().Name);
                await Task.Delay(options.Value.PollInterval, stoppingToken);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The market scheduler's tick failed ({ExceptionType})")]
    private static partial void LogTickFailed(ILogger logger, string exceptionType);
}
