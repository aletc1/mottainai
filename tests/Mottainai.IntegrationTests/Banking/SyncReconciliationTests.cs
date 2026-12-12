using System.Net;
using System.Text.Json.Nodes;
using Mottainai.IntegrationTests.EnableBanking;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Banking;

/// <summary>Pending to booked reconciliation end to end, through the real importer and database (docs/decisions/0008-pending-booked-reconciliation.md).</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class SyncReconciliationTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    // Synthetic pair (tests/fixtures/enablebanking/synthetic): a hold with no reference, then the booked movement under a new one.
    private static readonly string HoldPage = FixturePaths.Read("synthetic", "pending-hold.json");
    private static readonly string Booked = JsonNode.Parse(FixturePaths.Read("synthetic", "booked-after-pending.json"))!["transactions"]![0]!.ToJsonString();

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
        host.PendingPage = HoldPage;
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
    public async Task WhatAPersonDecidedAboutAHold_IsCarriedToTheBookedMovement_LockedAndWithItsTags()
    {
        var host = await BankingTestHost.CreateAsync(postgres);
        await using var disposable = host;
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(owner);
        host.ServeMockAspsp();
        host.PendingPage = HoldPage;
        var connectionId = await host.ConnectBankAsync(owner, connector);
        await host.Processor.ProcessDueAsync(Ct);

        // The person classified the hold by hand and tagged it.
        await host.Database.ExecuteAsync($"""
            UPDATE transactions SET category_id = '{family.CategoryId}', classification_source = 'Manual', manual_locked = true, movement_type = 'Saving'
            WHERE description = 'Reserva Hotel Miramar' AND status = 'Pending';
            INSERT INTO transaction_tags (tenant_id, transaction_id, tag_id, source, created_at)
            SELECT tenant_id, id, '{family.TagId}', 'Manual', now() FROM transactions WHERE description = 'Reserva Hotel Miramar' AND status = 'Pending';
            """);
        host.PendingPage = """{"transactions":[]}""";
        host.ExtraBookedItems.Add(Booked);
        await SyncAsync(host, owner, connectionId);

        var booked = "FROM transactions WHERE entry_reference = 'B-1'";
        (await host.Database.ScalarAsync<string>($"SELECT category_id::text || '/' || classification_source || '/' || manual_locked::text || '/' || movement_type {booked}")).ShouldBe($"{family.CategoryId}/Manual/true/Saving");
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transaction_tags WHERE source = 'Manual' AND tag_id = '{family.TagId}' AND transaction_id = (SELECT id {booked})")).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AHoldThatBooksUnderTheSameReference_KeepsItsTagsOnceAndTheImportSucceeds()
    {
        var host = await BankingTestHost.CreateAsync(postgres);
        await using var disposable = host;
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(owner);
        host.ServeMockAspsp();
        // The hold has a reference this time, and the bank later books the same reference: the row converts in place, it is not replaced by a new one.
        var hold = JsonNode.Parse(HoldPage)!;
        hold["transactions"]![0]!["entry_reference"] = "H-9";
        host.PendingPage = hold.ToJsonString();
        var connectionId = await host.ConnectBankAsync(owner, connector);
        await host.Processor.ProcessDueAsync(Ct);

        await host.Database.ExecuteAsync($"""
            INSERT INTO transaction_tags (tenant_id, transaction_id, tag_id, source, created_at)
            SELECT tenant_id, id, '{family.TagId}', 'Manual', now() FROM transactions WHERE entry_reference = 'H-9' AND status = 'Pending';
            """);
        host.PendingPage = """{"transactions":[]}""";
        var booked = JsonNode.Parse(Booked)!;
        booked["entry_reference"] = "H-9";
        host.ExtraBookedItems.Add(booked.ToJsonString());
        await SyncAsync(host, owner, connectionId);

        (await host.Database.ScalarAsync<string>($"SELECT status FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}' ORDER BY started_at DESC LIMIT 1")).ShouldBe("Succeeded");
        (await host.Database.ScalarAsync<string>("SELECT status FROM transactions WHERE entry_reference = 'H-9'")).ShouldBe("Booked");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM transaction_tags WHERE transaction_id = (SELECT id FROM transactions WHERE entry_reference = 'H-9')")).ShouldBe(1);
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
