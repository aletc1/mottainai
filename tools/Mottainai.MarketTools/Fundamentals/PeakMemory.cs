using System.Diagnostics;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary><c>Process.PeakWorkingSet64</c> reports 0 on macOS, so the working set is sampled every 50 ms and the largest sample kept (a floor of the real peak; the report says so).</summary>
internal static class PeakMemory
{
    private static long _peak;
    private static Timer? _timer;

    public static void Start()
    {
        _timer ??= new Timer(_ =>
        {
            using var process = Process.GetCurrentProcess();
            var current = process.WorkingSet64;
            long seen;
            while (current > (seen = Interlocked.Read(ref _peak)) && Interlocked.CompareExchange(ref _peak, current, seen) != seen)
            {
            }
        }, null, 0, 50);
    }

    public static long Mebibytes => Math.Max(Interlocked.Read(ref _peak), Process.GetCurrentProcess().WorkingSet64) / 1048576;
}
