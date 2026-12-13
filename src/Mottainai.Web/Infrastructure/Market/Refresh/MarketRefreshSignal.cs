using System.Threading.Channels;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>Wakes the worker when a run is queued (by the scheduler or an administrator); the worker also looks at the queue every poll interval.</summary>
public sealed class MarketRefreshSignal
{
    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Wake() => _wake.Writer.TryWrite(true);

    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timer.CancelAfter(timeout);
        try
        {
            await _wake.Reader.ReadAsync(timer.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The interval passed with nothing to do: look at the database anyway.
        }
    }
}
