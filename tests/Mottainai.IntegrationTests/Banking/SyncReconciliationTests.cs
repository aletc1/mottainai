using System.Net;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Banking;

/// <summary>Pending to booked reconciliation end to end, through the real importer and database (docs/decisions/0008-pending-booked-reconciliation.md).</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class SyncReconciliationTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private const string Hold = """{"transaction_amount":{"currency":"DKK","amount":"9.99"},"credit_debit_indicator":"DBIT","status":"PDNG","booking_date":"2021-09-15","remittance_information":["Reserva Hotel Miramar"]}""";
    private const string Booked = """{"entry_reference":"B-1","transaction_amount":{"currency":"DKK","amount":"9.99"},"credit_debit_indicator":"DBIT","status":"BOOK","booking_date":"2021-09-16","value_date":"2021-09-16","remittance_information":["Reserva Hotel Miramar"]}""";

    private static async Task SyncAsync(BankingTestHost host, TestBrowser owner, Guid connectionId)
    {
        (await owner.PostAsync($"/api/bank-connections/{connectionId}/sync")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APendingMovementThatBooksUnderAnotherReference_IsReconciledOnce_AndASecondRunChangesNothing()
    {
        var host = await BankingTestHost.CreateAsync(postgres);
        await using var disposable = host;
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(owner);
        host.ServeMockAspsp();
        host.PendingPage = $$"""{"transactions":[{{Hold}}]}""";
        var connectionId = await host.ConnectBankAsync(owner, connector);
        await host.Processor.ProcessDueAsync(Ct);
        (await host.Database.ScalarAsync<string>("SELECT status FROM transactions WHERE description = 'Reserva Hotel Miramar'")).ShouldBe("Pending");

        // The hold disappears and a booked movement with another reference arrives.
        host.PendingPage = """{"transactions":[]}""";
        host.ExtraBookedItems.Add(Booked);
        await SyncAsync(host, owner, connectionId);

        (await host.Database.ScalarAsync<string>($"SELECT tx_reconciled::text || '/' || tx_new::text FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}' ORDER BY started_at LIMIT 1")).ShouldBe("1/1");
        (await host.Database.ScalarAsync<bool>("SELECT p.status = 'Superseded' AND p.superseded_by_id = b.id AND b.status = 'Booked' FROM transactions p, transactions b WHERE p.entry_reference IS NULL AND p.description = 'Reserva Hotel Miramar' AND b.entry_reference = 'B-1'")).ShouldBeTrue();
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM transactions WHERE description = 'Reserva Hotel Miramar'")).ShouldBe(2); // both are kept
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM audit_log WHERE action = 'transaction.reconciled'")).ShouldBe(1);
        (await host.Database.ScalarAsync<string>("SELECT details->>'rule' FROM audit_log WHERE action = 'transaction.reconciled'")).ShouldBe("T1");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM audit_log WHERE action = 'transaction.reconciled' AND details::text ~ '[0-9]+\\.[0-9]{2}|Reserva'")).ShouldBe(0); // ids and a rule only

        // The same answer again: nothing changes, nothing is counted, no new audit row, no new balance snapshot.
        var rows = await host.Database.ScalarAsync<long>("SELECT count(*) FROM transactions");
        var balances = await host.Database.ScalarAsync<long>("SELECT count(*) FROM balances");
        var changed = await host.Database.ScalarAsync<string>("SELECT string_agg(id::text || updated_at::text, ',' ORDER BY id) FROM transactions");
        await SyncAsync(host, owner, connectionId);

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || tx_new::text || '/' || tx_updated::text || '/' || tx_reconciled::text || '/' || tx_cancelled::text || '/' || tx_missing::text FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}' ORDER BY started_at DESC LIMIT 1")).ShouldBe("Succeeded/0/0/0/0/0");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM transactions")).ShouldBe(rows);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM balances")).ShouldBe(balances);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM audit_log WHERE action = 'transaction.reconciled'")).ShouldBe(1);
        (await host.Database.ScalarAsync<string>("SELECT string_agg(id::text || updated_at::text, ',' ORDER BY id) FROM transactions")).ShouldBe(changed);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ABookedMovementTheBankStopsReturning_IsFlaggedForReview_NotDeleted_AndStillCounts()
    {
        var host = await BankingTestHost.CreateAsync(postgres);
        await using var disposable = host;
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(owner);
        host.ServeMockAspsp();
        host.ExtraBookedItems.Add(Booked);
        var connectionId = await host.ConnectBankAsync(owner, connector);
        await host.Processor.ProcessDueAsync(Ct);

        host.ExtraBookedItems.Clear(); // the bank no longer returns B-1, inside the overlap window
        await SyncAsync(host, owner, connectionId);

        (await host.Database.ScalarAsync<string>("SELECT status || '/' || (missing_from_source_at IS NOT NULL)::text FROM transactions WHERE entry_reference = 'B-1'")).ShouldBe("Booked/true");
        (await host.Database.ScalarAsync<int>($"SELECT tx_missing FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}'")).ShouldBe(1);

        // It returns: the flag clears.
        host.ExtraBookedItems.Add(Booked);
        await SyncAsync(host, owner, connectionId);
        (await host.Database.ScalarAsync<bool>("SELECT missing_from_source_at IS NULL FROM transactions WHERE entry_reference = 'B-1'")).ShouldBeTrue();
    }
}
