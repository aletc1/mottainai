using Mottainai.IntegrationTests.EnableBanking;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Infrastructure.Banking.Sync;

namespace Mottainai.IntegrationTests.Banking;

/// <summary>The scheduled window across families: what it queues, what it skips and why, and that two replicas plan it once.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class SyncSchedulerTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    /// <summary>A window five minutes ago on the Madrid wall clock, so one is due right now whatever time the test runs.</summary>
    private static Dictionary<string, string?> WindowDueNow(Dictionary<string, string?>? more = null)
    {
        var local = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow.AddMinutes(-5), SyncTimeZone.Resolve("Europe/Madrid"));
        var settings = new Dictionary<string, string?> { ["Sync:Windows:0"] = local.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) };
        foreach (var (key, value) in more ?? [])
        {
            settings[key] = value;
        }

        return settings;
    }

    private async Task<(BankingTestHost Host, List<(Family Family, TestBrowser Owner, Guid ConnectionId)> Families)> StartAsync(int families, Dictionary<string, string?>? more = null)
    {
        var host = await BankingTestHost.CreateAsync(postgres, settings: WindowDueNow(more));
        host.ServeMockAspsp();
        var all = new List<(Family, TestBrowser, Guid)>();
        for (var i = 0; i < families; i++)
        {
            var family = await TenantTestData.CreateFamilyAsync(host.Database, $"fam{i}");
            await host.Database.ExecuteAsync($"UPDATE bank_connections SET status = 'Revoked' WHERE id = '{family.BankConnectionId}'"); // the fixture's own connection is not under test
            var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
            var connector = await host.ActivateConnectorAsync(owner, $"Conector {i}");
            all.Add((family, owner, await host.ConnectBankAsync(owner, connector)));
        }

        while (await host.Processor.ProcessDueAsync(Ct) > 0)
        {
            // The initial imports.
        }

        return (host, all);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWindow_QueuesOneScheduledRunPerUsableConnectionOfEveryFamily_RunsThemApart_AndClosesWithCounts()
    {
        var (host, families) = await StartAsync(2);
        await using var disposable = host;
        var now = DateTimeOffset.UtcNow;

        var window = await host.Windows.PlanDueWindowAsync(now, Ct);

        window.ShouldNotBeNull();
        window.Connections.ShouldBe(2);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_runs WHERE trigger = 'Scheduled' AND status = 'Queued' AND scheduled_for IS NOT NULL")).ShouldBe(2);
        // Each run belongs to the tenant of its own connection: the planner never mixes data.
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_runs r JOIN bank_connections c ON c.id = r.bank_connection_id WHERE r.trigger = 'Scheduled' AND r.tenant_id <> c.tenant_id")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>("SELECT count(DISTINCT tenant_id) FROM sync_runs WHERE trigger = 'Scheduled'")).ShouldBe(2);

        (await host.Windows.CloseFinishedWindowsAsync(now, Ct)).ShouldBe(0); // its runs have not ended

        while (await host.Processor.ProcessDueAsync(Ct) > 0)
        {
        }

        (await host.Database.ScalarAsync<string>("SELECT string_agg(status || ':' || unattended::text || ':' || tx_new::text, ',') FROM sync_runs WHERE trigger = 'Scheduled'")).ShouldBe("Succeeded:true:0,Succeeded:true:0");
        (await host.Windows.CloseFinishedWindowsAsync(now, Ct)).ShouldBe(1);
        (await host.Database.ScalarAsync<string>("SELECT connections::text || '/' || succeeded::text || '/' || failed::text || '/' || tx_new::text || '/' || budget_used::text || '/' || (finished_at IS NOT NULL)::text FROM sync_windows")).ShouldBe("2/2/0/0/2/true");

        // The same window is never planned twice.
        (await host.Windows.PlanDueWindowAsync(now, Ct)).ShouldBeNull();
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_runs WHERE trigger = 'Scheduled'")).ShouldBe(2);
        families.Count.ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OneFamilysFailingBank_DoesNotStopTheOthers_AndShowsInTheWindowCounts()
    {
        var (host, families) = await StartAsync(2);
        await using var disposable = host;
        var failing = families[1].ConnectionId;
        var failingSession = await host.Database.ScalarAsync<string>($"SELECT eb_session_id FROM bank_connections WHERE id = '{failing}'");
        host.ServeMockAspsp(r => r.Path.Contains(failingSession!, StringComparison.Ordinal) && r.Path.EndsWith("/transactions", StringComparison.Ordinal) ? FakeResponse.Error(503, "ASPSP_ERROR") : null);
        var now = DateTimeOffset.UtcNow;

        await host.Windows.PlanDueWindowAsync(now, Ct);
        while (await host.Processor.ProcessDueAsync(Ct) > 0)
        {
        }

        (await host.Database.ScalarAsync<string>($"SELECT status FROM sync_runs WHERE bank_connection_id = '{families[0].ConnectionId}' AND trigger = 'Scheduled'")).ShouldBe("Succeeded");
        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || error_code FROM sync_runs WHERE bank_connection_id = '{failing}' AND trigger = 'Scheduled'")).ShouldBe("Failed/bank-unavailable");
        await host.Windows.CloseFinishedWindowsAsync(now, Ct);
        (await host.Database.ScalarAsync<string>("SELECT succeeded::text || '/' || failed::text FROM sync_windows")).ShouldBe("1/1");
        (await host.Database.ScalarAsync<bool>($"SELECT consecutive_failures = 1 AND next_attempt_at > now() FROM bank_connections WHERE id = '{failing}'")).ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ConnectionsThatCannotRunNow_AreSkippedWithAReason_AndTheRestStillRun()
    {
        var (host, families) = await StartAsync(4);
        await using var disposable = host;
        var (expired, waiting, busy, spent) = (families[0].ConnectionId, families[1].ConnectionId, families[2].ConnectionId, families[3].ConnectionId);
        await host.Database.ExecuteAsync($"UPDATE bank_connections SET valid_until = now() - interval '1 day' WHERE id = '{expired}'");
        await host.Database.ExecuteAsync($"UPDATE bank_connections SET consecutive_failures = 1, next_attempt_at = now() + interval '2 hours' WHERE id = '{waiting}'");
        await host.Database.ExecuteAsync($"UPDATE sync_runs SET status = 'Running', lease_until = now() + interval '5 minutes' WHERE bank_connection_id = '{busy}' AND false");
        await host.Database.ExecuteAsync($"""
            INSERT INTO sync_runs (id, tenant_id, bank_connection_id, trigger, started_at, status, lease_until, attempt, tx_new, tx_updated, tx_skipped, tx_reconciled, tx_cancelled, tx_missing, unattended)
            SELECT gen_random_uuid(), tenant_id, id, 'Manual', now(), 'Running', now() + interval '5 minutes', 1, 0, 0, 0, 0, 0, 0, true FROM bank_connections WHERE id = '{busy}'
            """);
        // Four runs in the last day already used the connection's unattended budget (the initial import counted as one).
        for (var i = 0; i < 3; i++)
        {
            await host.Database.ExecuteAsync($"""
                INSERT INTO sync_runs (id, tenant_id, bank_connection_id, trigger, started_at, finished_at, status, attempt, tx_new, tx_updated, tx_skipped, tx_reconciled, tx_cancelled, tx_missing, unattended)
                SELECT gen_random_uuid(), tenant_id, id, 'Scheduled', now() - interval '1 hour', now() - interval '1 hour', 'Succeeded', 1, 0, 0, 0, 0, 0, 0, true FROM bank_connections WHERE id = '{spent}'
                """);
        }

        var window = await host.Windows.PlanDueWindowAsync(DateTimeOffset.UtcNow, Ct);

        window.ShouldNotBeNull();
        (window.Connections, window.SkippedNotUsable, window.SkippedBackoff, window.SkippedInProgress, window.SkippedBudget).ShouldBe((0, 1, 1, 1, 1));
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_runs WHERE window_id IS NOT NULL")).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TwoReplicasPlanningTheSameWindow_QueueOneRunPerConnection()
    {
        var (host, _) = await StartAsync(2);
        await using var disposable = host;
        var now = DateTimeOffset.UtcNow;

        var planned = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => host.Windows.PlanDueWindowAsync(now, Ct), Ct)));

        planned.Count(w => w is not null).ShouldBe(1);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_windows")).ShouldBe(1);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_runs WHERE trigger = 'Scheduled'")).ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWindowThatWasBeingPlanned_IsNotClosed_AndOnceItsPlannerIsGone_IsResumedForTheConnectionsWithNoRun()
    {
        var (host, families) = await StartAsync(2);
        await using var disposable = host;
        var now = DateTimeOffset.UtcNow;
        (await host.Windows.PlanDueWindowAsync(now, Ct)).ShouldNotBeNull();

        // The process stopped after queueing the first connection only: no "planned" mark, and the second connection has no run.
        await host.Database.ExecuteAsync($"DELETE FROM sync_runs WHERE trigger = 'Scheduled' AND bank_connection_id = '{families[1].ConnectionId}'");
        await host.Database.ExecuteAsync("UPDATE sync_windows SET planned_at = NULL");

        // Still being planned as far as anyone can tell: it is not closed, and nobody else plans it yet.
        (await host.Windows.CloseFinishedWindowsAsync(now.AddMinutes(1), Ct)).ShouldBe(0);
        (await host.Windows.PlanDueWindowAsync(now.AddMinutes(1), Ct)).ShouldBeNull();

        // The planner never came back: the next tick takes the window over, queues only the missing run, and marks it planned.
        var resumed = await host.Windows.PlanDueWindowAsync(now.AddMinutes(6), Ct);

        resumed.ShouldNotBeNull();
        resumed.Connections.ShouldBe(2);
        resumed.PlannedAt.ShouldNotBeNull();
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_runs WHERE trigger = 'Scheduled'")).ShouldBe(2);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_windows")).ShouldBe(1);
        (await host.Windows.PlanDueWindowAsync(now.AddMinutes(7), Ct)).ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARetry_IsQueuedOnlyWhenTheBackoffHasPassed_AndTheBudgetHasRoom()
    {
        var (host, families) = await StartAsync(1);
        await using var disposable = host;
        var connection = families[0].ConnectionId;
        var now = DateTimeOffset.UtcNow;

        await host.Database.ExecuteAsync($"UPDATE bank_connections SET consecutive_failures = 1, next_attempt_at = now() + interval '1 hour' WHERE id = '{connection}'");
        (await host.Windows.QueueRetriesAsync(now, Ct)).ShouldBe(0);

        await host.Database.ExecuteAsync($"UPDATE bank_connections SET next_attempt_at = now() - interval '1 minute' WHERE id = '{connection}'");
        (await host.Windows.QueueRetriesAsync(now, Ct)).ShouldBe(1);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_runs WHERE trigger = 'Retry' AND status = 'Queued' AND scheduled_for IS NULL")).ShouldBe(1);
        (await host.Windows.QueueRetriesAsync(now, Ct)).ShouldBe(0); // one is already waiting

        await host.Processor.ProcessDueAsync(Ct);
        (await host.Database.ScalarAsync<bool>($"SELECT consecutive_failures = 0 AND next_attempt_at IS NULL FROM bank_connections WHERE id = '{connection}'")).ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task UnattendedRuns_NeverExceedTheDailyLimit_AcrossWindowsAndRetries()
    {
        var (host, families) = await StartAsync(1, new Dictionary<string, string?> { ["Sync:UnattendedDailyLimit"] = "3" });
        await using var disposable = host;
        var connection = families[0].ConnectionId;
        var now = DateTimeOffset.UtcNow;
        // The initial import already used one of the three. A window and two retries are asked for; the limit lets exactly two more through.
        await host.Windows.PlanDueWindowAsync(now, Ct);
        await host.Processor.ProcessDueAsync(Ct);

        for (var i = 0; i < 3; i++)
        {
            await host.Database.ExecuteAsync($"UPDATE bank_connections SET consecutive_failures = 1, next_attempt_at = now() - interval '1 minute' WHERE id = '{connection}'");
            await host.Windows.QueueRetriesAsync(now, Ct);
            await host.Processor.ProcessDueAsync(Ct);
        }

        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM sync_runs WHERE bank_connection_id = '{connection}' AND unattended")).ShouldBe(3);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM sync_runs WHERE bank_connection_id = '{connection}' AND trigger IN ('Scheduled', 'Retry')")).ShouldBe(2);
    }
}
