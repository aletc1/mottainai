using Mottainai.IntegrationTests.Fixtures;
using Npgsql;

namespace Mottainai.IntegrationTests.Banking;

/// <summary>One run per connection at a time, whatever started it (docs/decisions/0009-sync-concurrency-control.md), and the time budget of an incremental run.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class SyncConcurrencyTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private async Task<(BankingTestHost Host, TestBrowser Owner, Guid ConnectionId)> StartAsync(IReadOnlyDictionary<string, string?>? settings = null)
    {
        var host = await BankingTestHost.CreateAsync(postgres, settings: settings);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(owner);
        host.ServeMockAspsp();
        var connectionId = await host.ConnectBankAsync(owner, connector);

        return (host, owner, connectionId);
    }

    private static Task AddRunAsync(BankingTestHost host, Guid connectionId, string trigger, string status, string lease = "NULL") =>
        host.Database.ExecuteAsync($"""
            INSERT INTO sync_runs (id, tenant_id, bank_connection_id, trigger, started_at, status, lease_until, attempt, tx_new, tx_updated, tx_skipped, tx_reconciled, tx_cancelled, tx_missing, unattended, bank_calls)
            SELECT gen_random_uuid(), tenant_id, id, '{trigger}', now(), '{status}', {lease}, 1, 0, 0, 0, 0, 0, 0, false, 0 FROM bank_connections WHERE id = '{connectionId}'
            """);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheDatabase_RefusesASecondRunningRunOfTheSameConnection()
    {
        var (host, _, connectionId) = await StartAsync();
        await using var disposable = host;
        await host.Database.ExecuteAsync($"UPDATE sync_runs SET status = 'Running', lease_until = now() + interval '1 minute' WHERE bank_connection_id = '{connectionId}'");

        var second = await Should.ThrowAsync<PostgresException>(() => AddRunAsync(host, connectionId, "Scheduled", "Running", "now() + interval '1 minute'"));

        second.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        second.ConstraintName.ShouldBe("ux_sync_runs_running");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARunWaitsWhileAnotherRunOfTheConnectionIsExecuting_ThenIsTakenAfterIt()
    {
        var (host, _, connectionId) = await StartAsync();
        await using var disposable = host;
        // The initial import (queued by the callback) is executing under a live lease; a scheduled run was queued behind it.
        await host.Database.ExecuteAsync($"UPDATE sync_runs SET status = 'Running', attempt = 1, lease_until = now() + interval '1 minute' WHERE bank_connection_id = '{connectionId}'");
        await AddRunAsync(host, connectionId, "Scheduled", "Queued");

        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(0);
        (await host.Database.ScalarAsync<string>($"SELECT string_agg(trigger || ':' || status, ',' ORDER BY trigger) FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Callback:Running,Scheduled:Queued");

        await host.Database.ExecuteAsync($"UPDATE sync_runs SET status = 'Succeeded', lease_until = NULL, finished_at = now() WHERE bank_connection_id = '{connectionId}' AND trigger = 'Callback'");
        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(1);

        (await host.Database.ScalarAsync<string>($"SELECT status FROM sync_runs WHERE trigger = 'Scheduled' AND bank_connection_id = '{connectionId}'")).ShouldBe("Succeeded");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ACallbackRunAndAScheduledRunQueuedTogether_RunOneAfterTheOther_AndNeitherIsLost()
    {
        var (host, _, connectionId) = await StartAsync();
        await using var disposable = host;
        await AddRunAsync(host, connectionId, "Scheduled", "Queued");

        var taken = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => host.Processor.ProcessDueAsync(Ct), Ct)));
        await host.Processor.ProcessDueAsync(Ct); // whatever the race left waiting

        taken.Sum().ShouldBeGreaterThanOrEqualTo(1);
        (await host.Database.ScalarAsync<string>($"SELECT string_agg(trigger || ':' || status, ',' ORDER BY trigger) FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Callback:Succeeded,Scheduled:Succeeded");
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id IN (SELECT bank_account_id FROM bank_connection_accounts WHERE bank_connection_id = '{connectionId}')")).ShouldBe(55);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnIncrementalRunThatExceedsItsTimeBudget_FailsWithTimeBudget_AndIsNotRequeued()
    {
        var (host, owner, connectionId) = await StartAsync(new Dictionary<string, string?> { ["Sync:RunTimeBudget"] = "00:00:01" });
        await using var disposable = host;
        await host.Processor.ProcessDueAsync(Ct); // the initial import has no budget
        (await host.Database.ScalarAsync<string>($"SELECT status FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Succeeded");

        host.ServeMockAspsp(request =>
        {
            if (request.Path.EndsWith("/balances", StringComparison.Ordinal))
            {
                Thread.Sleep(TimeSpan.FromSeconds(4)); // a bank that takes longer than the whole budget
            }

            return null;
        });
        (await owner.PostAsync($"/api/bank-connections/{connectionId}/sync")).StatusCode.ShouldBe(System.Net.HttpStatusCode.Accepted);
        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(1);

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || error_code FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}'")).ShouldBe("Failed/time-budget");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_run_accounts WHERE status = 'Running'")).ShouldBe(0);
        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(0);
    }
}
