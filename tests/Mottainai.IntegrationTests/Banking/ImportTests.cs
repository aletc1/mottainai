using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.EnableBanking;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Import;

namespace Mottainai.IntegrationTests.Banking;

[Collection(PostgresCollectionDefinition.Name)]
public class ImportTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private const string Captured = "55";

    /// <summary>A family, a signed-in owner with an active connector and the fake bank serving the captured Mock ASPSP account.</summary>
    private async Task<(BankingTestHost Host, Family Family, TestBrowser Owner, Guid Connector)> StartAsync(bool serveMock = true)
    {
        var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(owner);
        if (serveMock)
        {
            host.ServeMockAspsp();
        }

        return (host, family, owner, connector);
    }

    private static Task<long> CountAsync(BankingTestHost host, string sql) => host.Database.ScalarAsync<long>(sql);

    private static string Mine(Guid connectionId) => $"(SELECT bank_account_id FROM bank_connection_accounts WHERE bank_connection_id = '{connectionId}')";

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheFirstImport_StoresTheWholeHistory_TheDetailsAndTheBalances_AndRecordsWhatItDid()
    {
        var (host, _, owner, connector) = await StartAsync();
        await using var disposable = host;
        var connectionId = await host.ConnectBankAsync(owner, connector);

        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(1);

        var run = $"(SELECT id FROM sync_runs WHERE bank_connection_id = '{connectionId}')";
        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || attempt::text || '/' || tx_new::text || '/' || tx_updated::text FROM sync_runs WHERE id = {run}")).ShouldBe($"Succeeded/1/{Captured}/0");
        (await CountAsync(host, $"SELECT count(*) FROM transactions WHERE bank_account_id IN {Mine(connectionId)}")).ShouldBe(55);
        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || tx_new::text || '/' || tx_skipped::text || '/' || oldest_booking_date::text || '/' || newest_booking_date::text || '/' || strategy FROM sync_run_accounts WHERE sync_run_id = {run}"))
            .ShouldBe("Succeeded/55/0/2021-01-13/2021-09-14/10y"); // the Mock ASPSP's "longest" is not trusted: the deepest window that answered is the depth
        (await CountAsync(host, $"SELECT count(*) FROM balances WHERE bank_account_id IN {Mine(connectionId)}")).ShouldBe(3);
        (await host.Database.ScalarAsync<bool>($"SELECT iban_masked LIKE 'DK77 **** **** **** ____' AND currency = 'DKK' FROM bank_accounts WHERE id IN {Mine(connectionId)}")).ShouldBeTrue();
        (await CountAsync(host, "SELECT count(*) FROM transactions WHERE raw::text LIKE '%DK77%' AND raw::text ~ 'DK[0-9]{20}'")).ShouldBe(0); // no full IBAN is ever stored
        (await host.Database.ScalarAsync<bool>($"SELECT last_sync_at IS NOT NULL AND last_error_code IS NULL FROM bank_connections WHERE id = '{connectionId}'")).ShouldBeTrue();
        (await host.Database.ScalarAsync<string>("SELECT string_agg(action, ',' ORDER BY at) FROM audit_log WHERE action LIKE 'import.%'")).ShouldBe("import.started,import.finished");

        // The connection page shows it, with the history depth per account.
        var detail = await TestBrowser.ReadJsonAsync(await owner.GetAsync($"/api/bank-connections/{connectionId}"));
        var shown = detail.GetProperty("runs")[0];
        shown.GetProperty("status").GetString().ShouldBe("Succeeded");
        var account = shown.GetProperty("accounts")[0];
        account.GetProperty("strategy").GetString().ShouldBe("10y");
        account.GetProperty("txNew").GetInt32().ShouldBe(55);
        account.GetProperty("oldestBookingDate").GetString().ShouldBe("2021-01-13");
        detail.GetProperty("accounts")[0].GetProperty("importedHere").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ImportingTwice_AddsNothing_AndSyncNowAsksOnlyForTheTailWithAWeekOfOverlap()
    {
        var (host, _, owner, connector) = await StartAsync();
        await using var disposable = host;
        var connectionId = await host.ConnectBankAsync(owner, connector);
        await host.Processor.ProcessDueAsync(Ct);
        var firstCalls = host.Bank.Requests.Count(r => r.Path.EndsWith("/transactions", StringComparison.Ordinal));

        var sync = await owner.PostAsync($"/api/bank-connections/{connectionId}/sync");
        sync.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await host.Processor.ProcessDueAsync(Ct);

        (await CountAsync(host, $"SELECT count(*) FROM transactions WHERE bank_account_id IN {Mine(connectionId)}")).ShouldBe(55);
        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || tx_new::text || '/' || tx_updated::text FROM sync_runs WHERE bank_connection_id = '{connectionId}' AND trigger = 'Manual'")).ShouldBe("Succeeded/0/0");
        (await host.Database.ScalarAsync<string>($"SELECT strategy FROM sync_run_accounts WHERE sync_run_id = (SELECT id FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}')")).ShouldBe("incremental");
        (await CountAsync(host, $"SELECT count(*) FROM balances WHERE bank_account_id IN {Mine(connectionId)}")).ShouldBe(3); // the same balance is not stored again

        // The incremental request starts a week before the last booked movement (2021-09-14), and sends no strategy.
        var incremental = host.Bank.Requests.Where(r => r.Path.EndsWith("/transactions", StringComparison.Ordinal)).Skip(firstCalls).First(r => r.Parameter("transaction_status") is null);
        incremental.Parameter("date_from").ShouldBe("2021-09-07");
        incremental.Parameter("strategy").ShouldBeNull();
        (await host.Database.ScalarAsync<string>($"SELECT details->>'status' || '/' || (details->>'new') FROM audit_log WHERE action = 'import.finished' ORDER BY at DESC LIMIT 1")).ShouldBe("Succeeded/0");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM audit_log WHERE action = 'sync.manual'")).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASyncNow_BringsOnlyTheNewMovements()
    {
        var (host, _, owner, connector) = await StartAsync();
        await using var disposable = host;
        var connectionId = await host.ConnectBankAsync(owner, connector);
        await host.Processor.ProcessDueAsync(Ct);

        host.ExtraBookedItems.Add("""{"entry_reference":"NEW-1","transaction_amount":{"currency":"DKK","amount":"12.50"},"credit_debit_indicator":"DBIT","status":"BOOK","booking_date":"2021-09-15","value_date":"2021-09-15","remittance_information":["Cafe nuevo"]}""");
        (await owner.PostAsync($"/api/bank-connections/{connectionId}/sync")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await host.Processor.ProcessDueAsync(Ct);

        (await CountAsync(host, $"SELECT count(*) FROM transactions WHERE bank_account_id IN {Mine(connectionId)}")).ShouldBe(56);
        (await host.Database.ScalarAsync<string>($"SELECT tx_new::text || '/' || tx_updated::text FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}'")).ShouldBe("1/0");
        (await host.Database.ScalarAsync<string>("SELECT amount::text || '/' || movement_type FROM transactions WHERE entry_reference = 'NEW-1'")).ShouldBe("-12.50/Expense");
        (await host.Database.ScalarAsync<string>($"SELECT newest_booking_date::text FROM sync_run_accounts WHERE sync_run_id = (SELECT id FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}')")).ShouldBe("2021-09-15");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APendingMovementStoredUnderAnOlderDate_IsUpdatedWhenItComesBackBooked_NotInsertedAgain()
    {
        var (host, _, owner, connector) = await StartAsync();
        await using var disposable = host;
        var connectionId = await host.ConnectBankAsync(owner, connector);
        await host.Processor.ProcessDueAsync(Ct);

        // A card hold stored as pending under a date before everything the fake bank returns (it ignores date_from and answers the whole history), booked later under the same reference.
        var id = await host.Database.ScalarAsync<Guid>($"SELECT id FROM transactions WHERE bank_account_id IN {Mine(connectionId)} AND entry_reference IS NOT NULL AND booking_date >= '2021-09-08' ORDER BY booking_date DESC LIMIT 1");
        await host.Database.ExecuteAsync($"UPDATE transactions SET status = 'Pending', booking_date = '2020-12-01' WHERE id = '{id}'");

        (await owner.PostAsync($"/api/bank-connections/{connectionId}/sync")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await host.Processor.ProcessDueAsync(Ct);

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || tx_new::text || '/' || tx_updated::text FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}'")).ShouldBe("Succeeded/0/1");
        (await CountAsync(host, $"SELECT count(*) FROM transactions WHERE bank_account_id IN {Mine(connectionId)}")).ShouldBe(55);
        (await host.Database.ScalarAsync<string>($"SELECT status FROM transactions WHERE id = '{id}'")).ShouldBe("Booked");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SyncNow_IsOneAtATime_AndNeedsAUsableConnection()
    {
        var (host, _, owner, connector) = await StartAsync();
        await using var disposable = host;
        var other = await TenantTestData.CreateFamilyAsync(host.Database, "other");
        var outsider = await host.SignInAsync(other.OwnerUserId, other.TenantId);
        var connectionId = await host.ConnectBankAsync(owner, connector);

        // The import started by the callback has not run yet.
        var busy = await owner.PostAsync($"/api/bank-connections/{connectionId}/sync");
        busy.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await TestBrowser.ReadJsonAsync(busy)).GetProperty("title").GetString().ShouldBe("import-in-progress");

        await host.Processor.ProcessDueAsync(Ct);
        (await outsider.PostAsync($"/api/bank-connections/{connectionId}/sync")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await owner.DeleteAsync($"/api/bank-connections/{connectionId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var revoked = await owner.PostAsync($"/api/bank-connections/{connectionId}/sync");
        (await TestBrowser.ReadJsonAsync(revoked)).GetProperty("title").GetString().ShouldBe("connection-not-usable");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WhenOneAccountFails_TheOthersAreImported_TheFailureIsVisible_AndTheNextRunFixesIt()
    {
        var (host, _, owner, connector) = await StartAsync(serveMock: false);
        await using var disposable = host;
        host.ServeMockAspsp(r => r.Method == "POST" && r.Path == "/sessions" ? FakeResponse.Ok(BankingTestHost.SessionJson("sess-1", ["GOOD", "BAD"])) : null);
        var connectionId = await host.ConnectBankAsync(owner, connector);
        host.ServeMockAspsp(r => r.Path.Contains("BAD", StringComparison.Ordinal) && r.Path.EndsWith("/transactions", StringComparison.Ordinal) ? FakeResponse.Error(503, "ASPSP_ERROR") : null);

        await host.Processor.ProcessDueAsync(Ct);

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || coalesce(error_code, 'none') FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Partial/bank-unavailable");
        (await CountAsync(host, "SELECT count(*) FROM transactions t JOIN bank_accounts a ON a.id = t.bank_account_id WHERE a.eb_identification_hash = 'GOOD'")).ShouldBe(55);
        (await CountAsync(host, "SELECT count(*) FROM transactions t JOIN bank_accounts a ON a.id = t.bank_account_id WHERE a.eb_identification_hash = 'BAD'")).ShouldBe(0);
        (await host.Database.ScalarAsync<string>($"SELECT string_agg(a.eb_identification_hash || ':' || r.status || ':' || coalesce(r.error_code, '-'), ',' ORDER BY a.eb_identification_hash) FROM sync_run_accounts r JOIN bank_accounts a ON a.id = r.bank_account_id WHERE r.sync_run_id IN (SELECT id FROM sync_runs WHERE bank_connection_id = '{connectionId}')"))
            .ShouldBe("BAD:Failed:bank-unavailable,GOOD:Succeeded:-");
        (await host.Database.ScalarAsync<string>($"SELECT last_error_code FROM bank_connections WHERE id = '{connectionId}'")).ShouldBe("bank-unavailable");
        var shown = (await TestBrowser.ReadJsonAsync(await owner.GetAsync("/api/bank-connections"))).EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == connectionId);
        shown.GetProperty("latestRun").GetProperty("status").GetString().ShouldBe("Partial");

        // The bank recovers: the next run imports the account that failed and leaves the other alone.
        host.ServeMockAspsp();
        (await owner.PostAsync($"/api/bank-connections/{connectionId}/sync")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await host.Processor.ProcessDueAsync(Ct);

        (await host.Database.ScalarAsync<string>($"SELECT status FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}'")).ShouldBe("Succeeded");
        (await CountAsync(host, "SELECT count(*) FROM transactions t JOIN bank_accounts a ON a.id = t.bank_account_id WHERE a.eb_identification_hash = 'BAD'")).ShouldBe(55);
        (await CountAsync(host, "SELECT count(*) FROM transactions t JOIN bank_accounts a ON a.id = t.bank_account_id WHERE a.eb_identification_hash = 'GOOD'")).ShouldBe(55);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnExpiredSession_StopsTheRun_AndMarksTheConnectionExpired()
    {
        var (host, _, owner, connector) = await StartAsync(serveMock: false);
        await using var disposable = host;
        host.ServeMockAspsp(r => r.Method == "POST" && r.Path == "/sessions" ? FakeResponse.Ok(BankingTestHost.SessionJson("sess-1", ["ONE", "TWO"])) : null);
        var connectionId = await host.ConnectBankAsync(owner, connector);
        host.ServeMockAspsp(r => r.Path.EndsWith("/details", StringComparison.Ordinal) ? FakeResponse.Error(401, "EXPIRED_SESSION") : null);

        await host.Processor.ProcessDueAsync(Ct);

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || error_code FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Failed/session-expired");
        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || last_error_code FROM bank_connections WHERE id = '{connectionId}'")).ShouldBe("Expired/session-expired");
        (await CountAsync(host, "SELECT count(*) FROM sync_run_accounts WHERE status = 'Failed' AND error_code = 'session-expired'")).ShouldBe(2); // the second was not even tried
        host.Bank.Requests.Count(r => r.Path.EndsWith("/details", StringComparison.Ordinal)).ShouldBe(1);
        (await TestBrowser.ReadJsonAsync(await owner.GetAsync("/api/bank-connections"))).EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == connectionId).GetProperty("status").GetString().ShouldBe("Expired");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARunWhoseWorkerDied_IsResumedWhenItsLeaseExpires_AndNeverBefore()
    {
        var (host, _, owner, connector) = await StartAsync();
        await using var disposable = host;
        var connectionId = await host.ConnectBankAsync(owner, connector);
        // A worker took the run and died: Running, lease still valid.
        await host.Database.ExecuteAsync($"UPDATE sync_runs SET status = 'Running', attempt = 1, lease_until = now() + interval '1 minute' WHERE bank_connection_id = '{connectionId}'");

        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(0); // its worker may still be alive: hands off
        (await CountAsync(host, $"SELECT count(*) FROM transactions WHERE bank_account_id IN {Mine(connectionId)}")).ShouldBe(0);

        await host.Database.ExecuteAsync($"UPDATE sync_runs SET lease_until = now() - interval '1 second' WHERE bank_connection_id = '{connectionId}'");
        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(1);

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || attempt::text || '/' || tx_new::text FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Succeeded/2/55");
        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(0); // finished runs are not taken again
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARunThatKeepsDying_IsFailedInsteadOfResumedForever()
    {
        var (host, _, owner, connector) = await StartAsync();
        await using var disposable = host;
        var connectionId = await host.ConnectBankAsync(owner, connector);
        await host.Database.ExecuteAsync($"UPDATE sync_runs SET status = 'Running', attempt = 5, lease_until = now() - interval '1 second' WHERE bank_connection_id = '{connectionId}'");

        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(0);

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || error_code FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Failed/too-many-attempts");
        host.Calls("GET", "/application").ShouldBe(1); // only the connector's own validation: the bank was never asked for data
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TwoReplicasLookingAtTheSameRun_OnlyOneRunsIt()
    {
        var (host, _, owner, connector) = await StartAsync();
        await using var disposable = host;
        var connectionId = await host.ConnectBankAsync(owner, connector);

        var taken = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => host.Processor.ProcessDueAsync(Ct), Ct)));

        taken.Sum().ShouldBe(1);
        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || attempt::text FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Succeeded/1");
        (await CountAsync(host, "SELECT count(*) FROM audit_log WHERE action = 'import.started'")).ShouldBe(1);
        (await CountAsync(host, $"SELECT count(*) FROM transactions WHERE bank_account_id IN {Mine(connectionId)}")).ShouldBe(55);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WhenTheApplicationStopsMidImport_TheRunGoesBackToTheQueue_AndTheNextWorkerFinishesIt()
    {
        var (host, _, owner, connector) = await StartAsync(serveMock: false);
        await using var disposable = host;
        var connectionId = await host.ConnectBankAsync(owner, connector);
        var reached = new TaskCompletionSource();
        using var release = new ManualResetEventSlim();
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        host.ServeMockAspsp(request =>
        {
            if (request.Path.EndsWith("/transactions", StringComparison.Ordinal))
            {
                reached.TrySetResult();
                release.Wait(TimeSpan.FromSeconds(10));
            }

            return null;
        });

        var running = host.Processor.ProcessDueAsync(stopping.Token);
        await reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        await stopping.CancelAsync();
        release.Set();
        (await running).ShouldBe(1); // it took the run, gave it back when told to stop, and returned

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || coalesce(lease_until::text, 'none') FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Queued/none");

        host.ServeMockAspsp();
        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(1);
        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || tx_new::text FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Succeeded/55");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APendingMovement_IsStoredAsPending_AndKeptAndFlaggedWhenTheBankNoLongerReturnsIt()
    {
        var (host, _, owner, connector) = await StartAsync();
        await using var disposable = host;
        var connectionId = await host.ConnectBankAsync(owner, connector);
        host.PendingPage = """{"transactions":[{"transaction_amount":{"currency":"DKK","amount":"9.99"},"credit_debit_indicator":"DBIT","status":"PDNG","booking_date":"2021-09-15","remittance_information":["Reserva"]}]}""";
        await host.Processor.ProcessDueAsync(Ct);
        (await host.Database.ScalarAsync<string>("SELECT status || '/' || amount::text FROM transactions WHERE description = 'Reserva'")).ShouldBe("Pending/-9.99");

        // Same pending movement again: nothing new. Then the bank drops it (it was booked under another text, or cancelled): the row stays, flagged, and is never deleted (0008).
        await owner.PostAsync($"/api/bank-connections/{connectionId}/sync");
        await host.Processor.ProcessDueAsync(Ct);
        (await CountAsync(host, "SELECT count(*) FROM transactions WHERE status = 'Pending'")).ShouldBe(1);
        host.PendingPage = """{"transactions":[]}""";
        await owner.PostAsync($"/api/bank-connections/{connectionId}/sync");
        await host.Processor.ProcessDueAsync(Ct);

        (await CountAsync(host, "SELECT count(*) FROM transactions WHERE status = 'Pending' AND missing_from_source_at IS NOT NULL")).ShouldBe(1);
        (await CountAsync(host, $"SELECT count(*) FROM transactions WHERE bank_account_id IN {Mine(connectionId)}")).ShouldBe(56);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WhenThePendingRequestFails_TheBookedOnesAreStillImported_AndNoPendingRowIsPruned()
    {
        var (host, _, owner, connector) = await StartAsync();
        await using var disposable = host;
        var connectionId = await host.ConnectBankAsync(owner, connector);
        host.PendingPage = """{"transactions":[{"transaction_amount":{"currency":"DKK","amount":"9.99"},"credit_debit_indicator":"DBIT","status":"PDNG","booking_date":"2021-09-15","remittance_information":["Reserva"]}]}""";
        await host.Processor.ProcessDueAsync(Ct);

        host.ServeMockAspsp(r => r.Parameter("transaction_status") == "PDNG" ? FakeResponse.Error(422, "WRONG_REQUEST_PARAMETERS") : null);
        await owner.PostAsync($"/api/bank-connections/{connectionId}/sync");
        await host.Processor.ProcessDueAsync(Ct);

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || (SELECT error_code FROM sync_run_accounts WHERE sync_run_id = r.id) FROM sync_runs r WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}'")).ShouldBe("Succeeded/pending-unavailable");
        (await CountAsync(host, "SELECT count(*) FROM transactions WHERE status = 'Pending'")).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APsuRejectedByTheBank_IsDroppedForTheRestOfTheRun_AndTheImportStillWorks()
    {
        var (host, _, owner, connector) = await StartAsync(serveMock: false);
        await using var disposable = host;
        var connectionId = await host.ConnectBankAsync(owner, connector);
        host.ServeMockAspsp(r => r.Has("psu-ip-address") ? FakeResponse.Error(400, "PSU_HEADER_INVALID") : null);
        var runId = await host.Database.ScalarAsync<Guid>($"SELECT id FROM sync_runs WHERE bank_connection_id = '{connectionId}'");
        await host.Database.ExecuteAsync($"UPDATE sync_runs SET status = 'Running', attempt = 1, lease_until = now() + interval '1 minute' WHERE id = '{runId}'");

        using (host.Database.AsTenant(await host.Database.ScalarAsync<Guid>($"SELECT tenant_id FROM sync_runs WHERE id = '{runId}'")))
        {
            await using var scope = host.Auth.Factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ConnectionImporter>().RunAsync(runId, new PsuContext("203.0.113.9", "Mozilla/5.0 SENTINEL-UA"), Ct);
        }

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || tx_new::text FROM sync_runs WHERE id = '{runId}'")).ShouldBe("Succeeded/55");
        var calls = host.Bank.Requests.Where(r => r.Path.StartsWith("/accounts/", StringComparison.Ordinal)).ToList();
        calls.First().Has("psu-ip-address").ShouldBeTrue(); // tried with them once
        calls.Skip(1).ShouldAllBe(r => !r.Has("psu-ip-address")); // and never again in this run
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSameAccountReachedUnderAnotherIdentificationHash_IsMergedNotImportedTwice()
    {
        var (host, family, owner, connector) = await StartAsync(serveMock: false);
        await using var disposable = host;
        var member = await host.SignInAsync(family.MemberUserId, family.TenantId);
        var membersConnector = await host.ActivateConnectorAsync(member, "De ella");
        host.EveryAccountHasTheSameIban = true;
        host.ServeMockAspsp(r => r.Method == "POST" && r.Path == "/sessions" ? FakeResponse.Ok(BankingTestHost.SessionJson(host.Calls("POST", "/sessions") == 1 ? "sess-1" : "sess-2", [host.Calls("POST", "/sessions") == 1 ? "HASH-A" : "HASH-B"])) : null);
        await host.ConnectBankAsync(owner, connector);
        await host.Processor.ProcessDueAsync(Ct);

        // Her connection reaches the same real account (same IBAN) under a different handle.
        var hers = await host.ConnectBankAsync(member, membersConnector);
        (await CountAsync(host, "SELECT count(*) FROM bank_accounts WHERE eb_identification_hash IN ('HASH-A', 'HASH-B')")).ShouldBe(2);
        await host.Processor.ProcessDueAsync(Ct);

        (await CountAsync(host, "SELECT count(*) FROM bank_accounts WHERE eb_identification_hash IN ('HASH-A', 'HASH-B')")).ShouldBe(1);
        (await host.Database.ScalarAsync<string>("SELECT eb_identification_hash FROM bank_accounts WHERE eb_identification_hash IN ('HASH-A', 'HASH-B')")).ShouldBe("HASH-A");
        (await CountAsync(host, "SELECT count(*) FROM transactions WHERE source = 'EnableBanking' AND tenant_id = '" + family.TenantId + "' AND bank_account_id IN (SELECT id FROM bank_accounts WHERE eb_identification_hash = 'HASH-A')")).ShouldBe(55);
        (await CountAsync(host, $"SELECT count(*) FROM bank_connection_accounts WHERE bank_connection_id = '{hers}'")).ShouldBe(1);
        (await host.Database.ScalarAsync<string>($"SELECT status FROM sync_runs WHERE bank_connection_id = '{hers}'")).ShouldBe("Succeeded");
        (await CountAsync(host, $"SELECT count(*) FROM sync_run_accounts WHERE sync_run_id = (SELECT id FROM sync_runs WHERE bank_connection_id = '{hers}')")).ShouldBe(0);
        (await CountAsync(host, "SELECT count(*) FROM audit_log WHERE action = 'bank.account_merged'")).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EachFamilysRunIsImportedInsideItsOwnTenant()
    {
        var host = await BankingTestHost.CreateAsync(postgres);
        await using var disposable = host;
        var a = await TenantTestData.CreateFamilyAsync(host.Database, "fam-a");
        var b = await TenantTestData.CreateFamilyAsync(host.Database, "fam-b");
        var ownerA = await host.SignInAsync(a.OwnerUserId, a.TenantId);
        var ownerB = await host.SignInAsync(b.OwnerUserId, b.TenantId);
        host.ServeMockAspsp(r => r.Method == "POST" && r.Path == "/sessions" ? FakeResponse.Ok(BankingTestHost.SessionJson($"sess-{host.Calls("POST", "/sessions")}", [host.Calls("POST", "/sessions") == 1 ? "FAM-A" : "FAM-B"])) : null);
        await host.ConnectBankAsync(ownerA, await host.ActivateConnectorAsync(ownerA));
        await host.ConnectBankAsync(ownerB, await host.ActivateConnectorAsync(ownerB));

        (await host.Processor.ProcessDueAsync(Ct)).ShouldBe(2);

        (await CountAsync(host, $"SELECT count(*) FROM transactions t JOIN bank_accounts acc ON acc.id = t.bank_account_id WHERE acc.eb_identification_hash = 'FAM-A' AND t.tenant_id = '{a.TenantId}'")).ShouldBe(55);
        (await CountAsync(host, $"SELECT count(*) FROM transactions t JOIN bank_accounts acc ON acc.id = t.bank_account_id WHERE acc.eb_identification_hash = 'FAM-B' AND t.tenant_id = '{b.TenantId}'")).ShouldBe(55);
        (await CountAsync(host, "SELECT count(*) FROM transactions t JOIN bank_accounts acc ON acc.id = t.bank_account_id WHERE t.tenant_id <> acc.tenant_id")).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheBackgroundWorker_ImportsRightAfterTheCallback_WithoutAnyoneDrivingIt()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres, settings: new Dictionary<string, string?> { ["Import:WorkerEnabled"] = "true", ["Import:PollInterval"] = "00:00:00.200" });
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(owner);
        host.ServeMockAspsp();

        var connectionId = await host.ConnectBankAsync(owner, connector);

        var finished = false;
        for (var waited = 0; waited < 300 && !finished; waited++)
        {
            finished = await host.Database.ScalarAsync<string>($"SELECT status FROM sync_runs WHERE bank_connection_id = '{connectionId}'") == "Succeeded";
            if (!finished)
            {
                await Task.Delay(100, Ct);
            }
        }

        finished.ShouldBeTrue("the worker did not import within 30 seconds");
        (await CountAsync(host, $"SELECT count(*) FROM transactions WHERE bank_account_id IN {Mine(connectionId)}")).ShouldBe(55);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SyncNow_IsForTheConnectionsOwnerOrAFamilyOwner_NotForAnyMember()
    {
        var (host, family, owner, connector) = await StartAsync();
        await using var disposable = host;
        var member = await host.SignInAsync(family.MemberUserId, family.TenantId);
        var ownersConnection = await host.ConnectBankAsync(owner, connector);
        await host.Processor.ProcessDueAsync(Ct);
        var membersConnector = await host.ActivateConnectorAsync(member, "De ella");
        host.ServeMockAspsp(r => r.Method == "POST" && r.Path == "/sessions" ? FakeResponse.Ok(BankingTestHost.SessionJson("sess-hers", ["HERS"])) : null);
        var membersConnection = await host.ConnectBankAsync(member, membersConnector);
        await host.Processor.ProcessDueAsync(Ct);

        // A member who does not own the connection cannot spend somebody else's calls to the bank (and would send their own address as the PSU).
        var refused = await member.PostAsync($"/api/bank-connections/{ownersConnection}/sync");
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TestBrowser.ReadJsonAsync(refused)).GetProperty("title").GetString().ShouldBe("not-allowed");
        (await CountAsync(host, $"SELECT count(*) FROM sync_runs WHERE bank_connection_id = '{ownersConnection}' AND trigger = 'Manual'")).ShouldBe(0);

        (await member.PostAsync($"/api/bank-connections/{membersConnection}/sync")).StatusCode.ShouldBe(HttpStatusCode.Accepted); // their own
        await host.Processor.ProcessDueAsync(Ct);
        (await owner.PostAsync($"/api/bank-connections/{membersConnection}/sync")).StatusCode.ShouldBe(HttpStatusCode.Accepted); // a family Owner may
    }
}
