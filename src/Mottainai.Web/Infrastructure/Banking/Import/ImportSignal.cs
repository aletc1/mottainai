using System.Collections.Concurrent;
using System.Threading.Channels;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Import;

namespace Mottainai.Web.Infrastructure.Banking.Import;

/// <summary>
/// The in-process half of the queue: a wake-up for the worker and the PSU contexts of the people who just started a run. Everything else is in the database. A PSU context holds an IP address,
/// so it lives only here, is taken once by the first attempt and is never persisted: a run resumed after a restart runs without it.
/// </summary>
public sealed class ImportSignal : IImportSignal
{
    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly ConcurrentDictionary<Guid, PsuContext> _psu = new();

    public void Enqueue(Guid tenantId, Guid runId, PsuContext? psu)
    {
        if (psu is not null)
        {
            _psu[runId] = psu;
        }

        _wake.Writer.TryWrite(true);
    }

    public PsuContext? TakePsu(Guid runId) => _psu.TryRemove(runId, out var psu) ? psu : null;

    /// <summary>Returns when something was enqueued or the interval passed, whichever comes first.</summary>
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
