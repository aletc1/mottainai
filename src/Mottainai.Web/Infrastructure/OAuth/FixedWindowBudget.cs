namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>A fixed-window counter: at most <c>limit</c> takes per <c>window</c>. In memory and per replica, like the rest of the limits.</summary>
public sealed class FixedWindowBudget(int limit, TimeSpan window, TimeProvider clock)
{
    private readonly object _lock = new();
    private DateTimeOffset _windowStart = DateTimeOffset.MinValue;
    private int _taken;

    public bool TryTake()
    {
        lock (_lock)
        {
            var now = clock.GetUtcNow();
            if (now - _windowStart >= window)
            {
                _windowStart = now;
                _taken = 0;
            }

            if (_taken >= limit)
            {
                return false;
            }

            _taken++;
            return true;
        }
    }
}
