using System.Collections.Concurrent;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market;

/// <summary>In-memory record of how each source is doing. It is persisted to <c>market_source_health</c> once the tables exist.</summary>
public sealed class MarketSourceHealthRecorder(TimeProvider clock) : IMarketSourceHealth
{
    private readonly ConcurrentDictionary<string, SourceHealthSnapshot> _sources = new();

    public void Record(string source, bool success, string? code)
    {
        var now = clock.GetUtcNow();
        _sources.AddOrUpdate(
            source,
            _ => success ? new SourceHealthSnapshot(source, now, null, null, 0) : new SourceHealthSnapshot(source, null, now, code, 1),
            (_, current) => success
                ? current with { LastSuccessAt = now, ConsecutiveFailures = 0 }
                : current with { LastFailureAt = now, LastErrorCode = code, ConsecutiveFailures = current.ConsecutiveFailures + 1 });
    }

    public IReadOnlyList<SourceHealthSnapshot> Snapshot() => [.. _sources.Values.OrderBy(s => s.Source, StringComparer.Ordinal)];
}
