using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Mottainai.IntegrationTests.EnableBanking;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Infrastructure.Banking.Sync;

namespace Mottainai.IntegrationTests.Banking;

/// <summary>The metrics and the alert events of synchronisation, and that they carry ids and codes only.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class SyncObservabilityTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private sealed class Metrics : IDisposable
    {
        private readonly MeterListener _listener = new();

        public Metrics()
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == SyncMetrics.MeterName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument.Name, value, tags));
            _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument.Name, value, tags));
            _listener.Start();
        }

        public ConcurrentQueue<(string Name, double Value, string Tags)> Seen { get; } = [];

        private void Record(string name, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags) =>
            Seen.Enqueue((name, value, string.Join(",", tags.ToArray().OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => $"{t.Key}={t.Value}"))));

        public double Sum(string name, string tags) => Seen.Where(m => m.Name == name && m.Tags == tags).Sum(m => m.Value);

        public void Dispose() => _listener.Dispose();
    }

    private static Dictionary<string, string?> WindowDueNow()
    {
        var local = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow.AddMinutes(-5), SyncTimeZone.Resolve("Europe/Madrid"));

        return new Dictionary<string, string?> { ["Sync:Windows:0"] = local.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) };
    }

    private async Task<(BankingTestHost Host, List<Guid> Connections)> StartAsync(int families, CapturingLoggerProvider? logs = null)
    {
        var host = await BankingTestHost.CreateAsync(postgres, settings: WindowDueNow(), loggerProvider: logs);
        host.ServeMockAspsp();
        var connections = new List<Guid>();
        for (var i = 0; i < families; i++)
        {
            var family = await TenantTestData.CreateFamilyAsync(host.Database, $"fam{i}");
            await host.Database.ExecuteAsync($"UPDATE bank_connections SET status = 'Revoked' WHERE id = '{family.BankConnectionId}'");
            var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
            connections.Add(await host.ConnectBankAsync(owner, await host.ActivateConnectorAsync(owner, $"Conector {i}")));
        }

        while (await host.Processor.ProcessDueAsync(Ct) > 0)
        {
        }

        return (host, connections);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWindow_EmitsTheRunConnectionAndWindowMetrics_WithTechnicalTagsOnly()
    {
        var (host, connections) = await StartAsync(2);
        await using var disposable = host;
        var failingSession = await host.Database.ScalarAsync<string>($"SELECT eb_session_id FROM bank_connections WHERE id = '{connections[1]}'");
        host.ServeMockAspsp(r => r.Path.Contains(failingSession!, StringComparison.Ordinal) && r.Path.EndsWith("/transactions", StringComparison.Ordinal) ? FakeResponse.Error(503, "ASPSP_ERROR") : null);
        using var metrics = new Metrics();
        var now = DateTimeOffset.UtcNow;

        await host.Windows.PlanDueWindowAsync(now, Ct);
        while (await host.Processor.ProcessDueAsync(Ct) > 0)
        {
        }

        await host.Windows.CloseFinishedWindowsAsync(now, Ct);

        metrics.Sum("sync.runs", "status=Succeeded,trigger=Scheduled").ShouldBe(1);
        metrics.Sum("sync.runs", "status=Failed,trigger=Scheduled").ShouldBe(1);
        metrics.Sum("sync.connections", "outcome=queued,reason=queued").ShouldBe(2);
        metrics.Sum("sync.connections", "outcome=succeeded,reason=none").ShouldBe(1);
        metrics.Sum("sync.connections", "outcome=failed,reason=bank-unavailable").ShouldBe(1);
        metrics.Sum("sync.budget.used", "trigger=Scheduled").ShouldBe(2);
        metrics.Sum("sync.windows", "status=planned").ShouldBe(1);
        metrics.Sum("sync.windows", "status=finished").ShouldBe(1);
        metrics.Seen.Count(m => m.Name == "sync.run.duration").ShouldBe(2);
        // No id, amount or text in any tag.
        metrics.Seen.ShouldAllBe(m => !m.Tags.Contains(connections[0].ToString(), StringComparison.OrdinalIgnoreCase) && !m.Tags.Contains("DKK", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAlertEvents_AreEmitted_ForAFailedWindow_ConsecutiveFailures_AndConsentsThatEndOrHaveEnded()
    {
        var logs = new CapturingLoggerProvider();
        var (host, connections) = await StartAsync(3, logs);
        await using var disposable = host;
        var (failing, expiring, expired) = (connections[0], connections[1], connections[2]);
        await host.Database.ExecuteAsync($"UPDATE bank_connections SET valid_until = now() + interval '2 days' WHERE id = '{expiring}'");
        await host.Database.ExecuteAsync($"UPDATE bank_connections SET status = 'Expired' WHERE id = '{expired}'");
        await host.Database.ExecuteAsync($"UPDATE bank_connections SET consecutive_failures = 2 WHERE id = '{failing}'");
        host.ServeMockAspsp(r => r.Path.EndsWith("/transactions", StringComparison.Ordinal) ? FakeResponse.Error(503, "ASPSP_ERROR") : null); // every bank is down
        var now = DateTimeOffset.UtcNow;

        await host.Windows.PlanDueWindowAsync(now, Ct);
        while (await host.Processor.ProcessDueAsync(Ct) > 0)
        {
        }

        await host.Windows.CloseFinishedWindowsAsync(now, Ct);

        var entries = logs.Entries;
        entries.ShouldContain(e => e.Contains($"event={SyncAlerts.ExpiringId}/ConnectionExpiring", StringComparison.Ordinal) && e.Contains(expiring.ToString(), StringComparison.OrdinalIgnoreCase) && e.Contains("expires in 2 days", StringComparison.Ordinal));
        entries.ShouldContain(e => e.Contains($"event={SyncAlerts.ExpiredId}/ConnectionExpired", StringComparison.Ordinal) && e.Contains(expired.ToString(), StringComparison.OrdinalIgnoreCase));
        entries.ShouldContain(e => e.Contains($"event={SyncAlerts.NeedsAttentionId}/ConnectionNeedsAttention", StringComparison.Ordinal) && e.Contains(failing.ToString(), StringComparison.OrdinalIgnoreCase) && e.Contains("3 failures in a row", StringComparison.Ordinal) && e.Contains("bank-unavailable", StringComparison.Ordinal));
        entries.ShouldContain(e => e.Contains($"event={SyncAlerts.WindowFailedId}/SyncWindowFailed", StringComparison.Ordinal) && e.Contains("none succeeded", StringComparison.Ordinal));
    }
}
