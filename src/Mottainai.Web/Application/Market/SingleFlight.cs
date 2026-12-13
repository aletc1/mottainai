using System.Collections.Concurrent;

namespace Mottainai.Web.Application.Market;

/// <summary>
/// Concurrent callers asking for the same key share one running fetch instead of each calling the source. Nothing is cached: the entry goes away when the fetch ends, success or
/// failure, so a failure is retried by the next caller. (Two replicas can still fetch twice: harmless, the writes are upserts by natural key.) The shared fetch does not take a
/// caller's cancellation token, so one caller leaving does not cancel it for the others; callers wait with <c>WaitAsync(token)</c>.
/// </summary>
public sealed class SingleFlight<TKey, T>
    where TKey : notnull
{
    private readonly ConcurrentDictionary<TKey, Lazy<Task<T>>> _inFlight = new();

    public Task<T> RunAsync(TKey key, Func<Task<T>> fetch)
    {
        while (true)
        {
            var created = new Lazy<Task<T>>(() => Invoke(fetch), LazyThreadSafetyMode.ExecutionAndPublication);
            var shared = _inFlight.GetOrAdd(key, created);
            if (!ReferenceEquals(shared, created) && shared.IsValueCreated && shared.Value.IsCompleted)
            {
                // A finished fetch whose entry has not been removed yet: it is not shared with a new caller (nothing is cached), so drop it and start again.
                _inFlight.TryRemove(new KeyValuePair<TKey, Lazy<Task<T>>>(key, shared));

                continue;
            }

            var task = shared.Value;
            if (ReferenceEquals(shared, created))
            {
                _ = task.ContinueWith(_ => _inFlight.TryRemove(new KeyValuePair<TKey, Lazy<Task<T>>>(key, shared)), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }

            return task;
        }
    }

    // A fetch that throws before its first await still becomes a faulted task, so the entry is always removed.
    private static async Task<T> Invoke(Func<Task<T>> fetch) => await fetch();
}
