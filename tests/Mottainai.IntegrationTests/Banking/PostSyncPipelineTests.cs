using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Application.Tenancy;

namespace Mottainai.IntegrationTests.Banking;

/// <summary>The classification hook that runs after each account's sync (S8 adds the rules engine as a step).</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class PostSyncPipelineTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private sealed class RecordingStep : IPostSyncStep
    {
        public ConcurrentQueue<(Guid AccountId, Guid[] Ids)> Calls { get; } = [];

        public Task ApplyAsync(Guid accountId, IReadOnlyCollection<Guid> transactionIds, Guid? syncRunId, CancellationToken cancellationToken)
        {
            Calls.Enqueue((accountId, [.. transactionIds]));

            return Task.CompletedTask;
        }
    }

    private sealed class FailingStep : IPostSyncStep
    {
        public Task ApplyAsync(Guid accountId, IReadOnlyCollection<Guid> transactionIds, Guid? syncRunId, CancellationToken cancellationToken) => throw new InvalidOperationException("SENTINEL-PIPELINE-TEXT-1");
    }

    private async Task<(BankingTestHost Host, Family Family, TestBrowser Owner, Guid ConnectionId)> StartAsync(Action<IServiceCollection>? services = null)
    {
        var host = await BankingTestHost.CreateAsync(postgres, configureServices: services);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(owner);
        host.ServeMockAspsp();

        return (host, family, owner, await host.ConnectBankAsync(owner, connector));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheHook_ReceivesTheNewBookedTransactions_OfEachAccount_AndTheMovementTypeIsSetFromTheSign()
    {
        var recorder = new RecordingStep();
        var (host, _, owner, connectionId) = await StartAsync(s => s.AddScoped<IPostSyncStep>(_ => recorder));
        await using var disposable = host;

        await host.Processor.ProcessDueAsync(Ct);

        recorder.Calls.Count.ShouldBe(1);
        recorder.Calls.Single().Ids.Length.ShouldBe(55);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM transactions WHERE movement_type = 'Unknown'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM transactions WHERE (amount < 0 AND movement_type <> 'Expense') OR (amount >= 0 AND movement_type <> 'Income')")).ShouldBe(0);

        // A later sync that brings one booked movement hands over that one; a sync that brings nothing hands over nothing.
        host.ExtraBookedItems.Add("""{"entry_reference":"NEW-1","transaction_amount":{"currency":"DKK","amount":"12.50"},"credit_debit_indicator":"CRDT","status":"BOOK","booking_date":"2021-09-15","value_date":"2021-09-15","remittance_information":["Ingreso nuevo"]}""");
        (await owner.PostAsync($"/api/bank-connections/{connectionId}/sync")).StatusCode.ShouldBe(System.Net.HttpStatusCode.Accepted);
        await host.Processor.ProcessDueAsync(Ct);
        var second = recorder.Calls.Where(c => c.Ids.Length > 0 && c.Ids.Length < 55).ToList();
        second.Count.ShouldBe(1);
        second.Single().Ids.Length.ShouldBe(1);
        (await host.Database.ScalarAsync<string>("SELECT movement_type FROM transactions WHERE entry_reference = 'NEW-1'")).ShouldBe("Income");

        (await owner.PostAsync($"/api/bank-connections/{connectionId}/sync")).StatusCode.ShouldBe(System.Net.HttpStatusCode.Accepted);
        await host.Processor.ProcessDueAsync(Ct);
        recorder.Calls.Last().Ids.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AHookThatFails_DoesNotFailTheImport_AndCarriesNoTextOfTheError()
    {
        var (host, _, _, connectionId) = await StartAsync(s => s.AddScoped<IPostSyncStep, FailingStep>());
        await using var disposable = host;

        await host.Processor.ProcessDueAsync(Ct);

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || tx_new::text FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Succeeded/55");
        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || coalesce(error_code, 'none') FROM sync_run_accounts WHERE sync_run_id IN (SELECT id FROM sync_runs WHERE bank_connection_id = '{connectionId}')")).ShouldBe("Succeeded/post-sync-failed");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_run_accounts WHERE error_code LIKE '%SENTINEL%'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM transactions")).ShouldBe(56); // the 55 imported and the family fixture's own
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheMovementTypeStep_IsIdempotent_HealsRowsWithoutAType_AndNeverTouchesADecisionBeyondTheSign()
    {
        var (host, family, _, connectionId) = await StartAsync();
        await using var disposable = host;
        await host.Processor.ProcessDueAsync(Ct);
        var account = await host.Database.ScalarAsync<Guid>($"SELECT bank_account_id FROM bank_connection_accounts WHERE bank_connection_id = '{connectionId}' LIMIT 1");
        await host.Database.ExecuteAsync($"UPDATE transactions SET movement_type = 'Unknown' WHERE id = (SELECT id FROM transactions WHERE bank_account_id = '{account}' AND amount < 0 LIMIT 1)");
        await host.Database.ExecuteAsync($"UPDATE transactions SET movement_type = 'Saving' WHERE id = (SELECT id FROM transactions WHERE bank_account_id = '{account}' AND amount < 0 AND movement_type = 'Expense' LIMIT 1)");

        // A person who re-typed a movement against its sign and so set a classification source: the next sync must leave it.
        await host.Database.ExecuteAsync($"UPDATE transactions SET movement_type = 'Income', classification_source = 'Manual' WHERE id = (SELECT id FROM transactions WHERE bank_account_id = '{account}' AND amount < 0 AND movement_type = 'Expense' LIMIT 1)");

        await RunAsync(host, family.TenantId, account);

        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id = '{account}' AND classification_source = 'Manual' AND movement_type = 'Income' AND amount < 0")).ShouldBe(1);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id = '{account}' AND movement_type = 'Unknown'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id = '{account}' AND movement_type = 'Saving'")).ShouldBe(1); // a decision, not overwritten

        var stamp = await host.Database.ScalarAsync<string>("SELECT string_agg(id::text || updated_at::text, ',' ORDER BY id) FROM transactions");
        await RunAsync(host, family.TenantId, account);
        (await host.Database.ScalarAsync<string>("SELECT string_agg(id::text || updated_at::text, ',' ORDER BY id) FROM transactions")).ShouldBe(stamp);
    }

    private static async Task RunAsync(BankingTestHost host, Guid tenantId, Guid accountId)
    {
        using var tenant = host.Auth.Factory.Services.GetRequiredService<ITenantScopeFactory>().BeginTenantScope(tenantId);
        await using var scope = host.Auth.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPostSyncPipeline>().RunAsync(accountId, [], null, Ct);
    }
}
