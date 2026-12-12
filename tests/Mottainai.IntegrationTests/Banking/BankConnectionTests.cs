using System.Net;
using System.Text.Json;
using Mottainai.IntegrationTests.EnableBanking;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Banking;

[Collection(PostgresCollectionDefinition.Name)]
public class BankConnectionTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;
    private const string Origin = AuthTestHost.Origin;

    private static async Task<string> ProblemAsync(HttpResponseMessage response) => (await TestBrowser.ReadJsonAsync(response)).GetProperty("title").GetString()!;

    private static object Connect(Guid connectorId, string bank = "Mock ASPSP", string psuType = "personal") => new { connectorId, aspspName = bank, country = "ES", psuType };

    /// <summary>Starts a connection and returns the <c>state</c> the app gave the bank.</summary>
    private static async Task<string> StartAsync(BankingTestHost host, TestBrowser browser, Guid connectorId, string bank = "Mock ASPSP")
    {
        var started = await browser.PostAsync("/api/bank-connections", Connect(connectorId, bank));
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync(Ct));
        (await TestBrowser.ReadJsonAsync(started)).GetProperty("redirectUrl").GetString().ShouldBe("https://bank.example/authorise?x=1");

        return host.SentState();
    }

    private static string CallbackPath(string state, string code = "code-1") => $"/banking/callback?code={code}&state={state}";

    /// <summary>The redirect of the bank: a top-level navigation coming from another site.</summary>
    private static Task<HttpResponseMessage> FollowBankRedirectAsync(TestBrowser browser, string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "cross-site");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Mode", "navigate");

        return browser.SendAsync(request);
    }

    private static string LocationOf(HttpResponseMessage response) => response.Headers.Location!.ToString();

    private static async Task<Guid> OneConnectionAsync(BankingTestHost host) => await host.Database.ScalarAsync<Guid>("SELECT id FROM bank_connections WHERE aspsp_name <> 'Fixture Bank' ORDER BY created_at LIMIT 1");

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ConnectingABank_FromTheStartToTheRedirect_CreatesTheConnectionItsAccountsAndTheQueuedImport()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connectorId = await host.ActivateConnectorAsync(browser);

        var state = await StartAsync(host, browser, connectorId);
        var callback = await FollowBankRedirectAsync(browser, CallbackPath(state));

        callback.StatusCode.ShouldBe(HttpStatusCode.Found);
        var connectionId = await OneConnectionAsync(host);
        LocationOf(callback).ShouldBe($"{Origin}/banks/{connectionId}");
        callback.Headers.CacheControl!.NoStore.ShouldBeTrue();
        callback.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);

        // What was sent to the bank: the state, the callback address and a consent a little shorter than the bank's maximum (180 days in the listing).
        var auth = JsonDocument.Parse(host.Bank.Requests.Single(r => r.Path == "/auth").Body).RootElement;
        auth.GetProperty("redirect_url").GetString().ShouldBe(BankingTestHost.CallbackUrl);
        auth.GetProperty("aspsp").GetProperty("name").GetString().ShouldBe("Mock ASPSP");
        var validUntil = auth.GetProperty("access").GetProperty("valid_until").GetDateTimeOffset();
        validUntil.ShouldBeInRange(DateTimeOffset.UtcNow.AddDays(179), DateTimeOffset.UtcNow.AddDays(180));

        host.Calls("POST", "/sessions").ShouldBe(1);
        JsonDocument.Parse(host.Bank.Requests.Single(r => r.Path == "/sessions").Body).RootElement.GetProperty("code").GetString().ShouldBe("code-1");

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || eb_session_id || '/' || owner_user_id::text || '/' || psu_type FROM bank_connections WHERE id = '{connectionId}'"))
            .ShouldBe($"Active/sess-1/{family.OwnerUserId}/personal");
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM bank_connection_accounts WHERE bank_connection_id = '{connectionId}'")).ShouldBe(1);
        (await host.Database.ScalarAsync<string>($"SELECT a.currency || '/' || a.kind || '/' || a.is_active::text || '/' || h.user_id::text || '/' || h.share::text FROM bank_accounts a JOIN bank_account_holders h ON h.bank_account_id = a.id WHERE a.bank_connection_id = '{connectionId}'"))
            .ShouldBe($"DKK/Current/true/{family.OwnerUserId}/1.0000");
        (await host.Database.ScalarAsync<string>($"SELECT trigger || '/' || status FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Callback/Queued");
        (await host.Database.ScalarAsync<string>("SELECT outcome_code FROM bank_authorisations ORDER BY created_at DESC LIMIT 1")).ShouldBe("connected");
        (await host.Database.ScalarAsync<string>("SELECT string_agg(action, ',' ORDER BY at) FROM audit_log WHERE action LIKE 'bank.%'")).ShouldBe("bank.authorisation_started,bank.connected");

        var list = (await TestBrowser.ReadJsonAsync(await browser.GetAsync("/api/bank-connections"))).EnumerateArray().Single(c => c.GetProperty("aspspName").GetString() == "Mock ASPSP");
        list.GetProperty("status").GetString().ShouldBe("Active");
        list.GetProperty("accountCount").GetInt32().ShouldBe(1);
        list.GetProperty("latestRun").GetProperty("status").GetString().ShouldBe("Queued");
        list.GetProperty("isMine").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSessionCookie_IsLax_SoItTravelsOnTheTopLevelRedirectFromTheBank()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = host.Auth.NewBrowser();

        var cookie = await host.Auth.OpenSessionAsync(browser, family.OwnerUserId, family.TenantId);

        // Strict would be withheld on a navigation that comes from another site, and the callback would never see the person.
        cookie.ShouldContain("samesite=lax", Case.Insensitive);
        cookie.ShouldContain("secure", Case.Insensitive);
        cookie.ShouldContain("httponly", Case.Insensitive);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AReplayedState_IsRefused_AndTheBankIsNotAskedAgain()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var state = await StartAsync(host, browser, await host.ActivateConnectorAsync(browser));
        (await FollowBankRedirectAsync(browser, CallbackPath(state))).StatusCode.ShouldBe(HttpStatusCode.Found);

        var replay = await FollowBankRedirectAsync(browser, CallbackPath(state, "code-2"));

        LocationOf(replay).ShouldBe($"{Origin}/banks?error=state_invalid");
        host.Calls("POST", "/sessions").ShouldBe(1);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM bank_connections WHERE aspsp_name <> 'Fixture Bank'")).ShouldBe(1);
        (await host.Database.ScalarAsync<string>("SELECT details->>'reason' FROM audit_log WHERE action = 'bank.callback_rejected'")).ShouldBe("reused");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnExpiredState_IsRefused_WithoutAskingTheBank()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var state = await StartAsync(host, browser, await host.ActivateConnectorAsync(browser));
        await host.Database.ExecuteAsync("UPDATE bank_authorisations SET expires_at = now() - interval '1 minute' WHERE outcome_code IS NULL");

        var callback = await FollowBankRedirectAsync(browser, CallbackPath(state));

        LocationOf(callback).ShouldBe($"{Origin}/banks?error=state_invalid");
        host.Calls("POST", "/sessions").ShouldBe(0);
        (await host.Database.ScalarAsync<string>("SELECT details->>'reason' FROM audit_log WHERE action = 'bank.callback_rejected'")).ShouldBe("expired");
    }

    [Theory]
    [InlineData("tampered")]
    [InlineData("truncated")]
    [InlineData("missing")]
    [Trait("Category", "Integration")]
    public async Task ATamperedTruncatedOrMissingState_IsRefused_WithoutAskingTheBank(string kind)
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var state = await StartAsync(host, browser, await host.ActivateConnectorAsync(browser));
        var bad = kind switch { "tampered" => (state[0] == 'A' ? 'B' : 'A') + state[1..], "truncated" => state[..20], _ => "" };

        var callback = await FollowBankRedirectAsync(browser, CallbackPath(bad));

        LocationOf(callback).ShouldBe($"{Origin}/banks?error=state_invalid");
        host.Calls("POST", "/sessions").ShouldBe(0);
        // The genuine state was not consumed by somebody else's mistake.
        (await FollowBankRedirectAsync(browser, CallbackPath(state))).Headers.Location!.ToString().ShouldStartWith($"{Origin}/banks/");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AStateOfAnotherPerson_IsRefusedAndBurned_EvenForSomeoneInTheSameFamily()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var member = await host.SignInAsync(family.MemberUserId, family.TenantId);
        var state = await StartAsync(host, owner, await host.ActivateConnectorAsync(owner));

        var stolen = await FollowBankRedirectAsync(member, CallbackPath(state));

        LocationOf(stolen).ShouldBe($"{Origin}/banks?error=state_invalid");
        host.Calls("POST", "/sessions").ShouldBe(0);
        (await host.Database.ScalarAsync<string>("SELECT details->>'reason' FROM audit_log WHERE action = 'bank.callback_rejected'")).ShouldBe("wrong-user");
        // Burned: even its rightful owner cannot use it now, and has to start again.
        LocationOf(await FollowBankRedirectAsync(owner, CallbackPath(state))).ShouldBe($"{Origin}/banks?error=state_invalid");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM bank_connections WHERE aspsp_name <> 'Fixture Bank'")).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AStateOfAnotherFamily_IsNotFound_AndLeavesTheOriginalUntouched()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var a = await TenantTestData.CreateFamilyAsync(host.Database, "fam-a");
        var b = await TenantTestData.CreateFamilyAsync(host.Database, "fam-b");
        var ownerA = await host.SignInAsync(a.OwnerUserId, a.TenantId);
        var ownerB = await host.SignInAsync(b.OwnerUserId, b.TenantId);
        var state = await StartAsync(host, ownerA, await host.ActivateConnectorAsync(ownerA));

        LocationOf(await FollowBankRedirectAsync(ownerB, CallbackPath(state))).ShouldBe($"{Origin}/banks?error=state_invalid");

        host.Calls("POST", "/sessions").ShouldBe(0);
        (await host.Database.ScalarAsync<string>($"SELECT details->>'reason' FROM audit_log WHERE tenant_id = '{b.TenantId}' AND action = 'bank.callback_rejected'")).ShouldBe("unknown");
        LocationOf(await FollowBankRedirectAsync(ownerA, CallbackPath(state))).ShouldStartWith($"{Origin}/banks/");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WhenThePersonCancelsAtTheBank_NothingIsCreated_AndTheStateIsSpent()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var state = await StartAsync(host, browser, await host.ActivateConnectorAsync(browser));

        var callback = await FollowBankRedirectAsync(browser, $"/banking/callback?error=access_denied&state={state}");

        LocationOf(callback).ShouldBe($"{Origin}/banks?error=bank_error");
        host.Calls("POST", "/sessions").ShouldBe(0);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM bank_connections WHERE aspsp_name <> 'Fixture Bank'")).ShouldBe(0);
        (await host.Database.ScalarAsync<string>("SELECT outcome_code FROM bank_authorisations ORDER BY created_at DESC LIMIT 1")).ShouldBe("bank-error");
        LocationOf(await FollowBankRedirectAsync(browser, CallbackPath(state))).ShouldBe($"{Origin}/banks?error=state_invalid");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WhenTheBankRefusesTheCode_TheSessionIsNotRetried_AndNothingIsCreated()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var state = await StartAsync(host, browser, await host.ActivateConnectorAsync(browser));
        host.Intercept(r => r is { Method: "POST", Path: "/sessions" } ? FakeResponse.Error(500, "ASPSP_ERROR") : null);

        var callback = await FollowBankRedirectAsync(browser, CallbackPath(state));

        LocationOf(callback).ShouldBe($"{Origin}/banks?error=session_failed");
        host.Calls("POST", "/sessions").ShouldBe(1); // never retried: the code is single use
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM bank_connections WHERE aspsp_name <> 'Fixture Bank'")).ShouldBe(0);
        (await host.Database.ScalarAsync<string>("SELECT outcome_code FROM bank_authorisations ORDER BY created_at DESC LIMIT 1")).ShouldBe("session-failed");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARedirectInABrowserWithNoSession_GoesToTheSpaWithTheCodeInTheFragment_AndCompletesAfterSignIn()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var state = await StartAsync(host, browser, await host.ActivateConnectorAsync(browser));

        // The bank's app opened its own browser: no cookie.
        var otherBrowser = host.Auth.NewBrowser();
        var callback = await FollowBankRedirectAsync(otherBrowser, CallbackPath(state, "code-9"));

        callback.StatusCode.ShouldBe(HttpStatusCode.Found);
        LocationOf(callback).ShouldBe($"{Origin}/banks/finish#state={state}&code=code-9&error=");
        host.Calls("POST", "/sessions").ShouldBe(0); // nothing is consumed before the person signs in

        // The SPA, once the person has signed in on that browser, posts what was in the fragment.
        await host.Auth.OpenSessionAsync(otherBrowser, family.OwnerUserId, family.TenantId);
        var completed = await otherBrowser.PostAsync("/api/bank-connections/complete", new { code = "code-9", state });

        completed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TestBrowser.ReadJsonAsync(completed)).GetProperty("accounts").GetInt32().ShouldBe(1);
        host.Calls("POST", "/sessions").ShouldBe(1);
        (await ProblemAsync(await otherBrowser.PostAsync("/api/bank-connections/complete", new { code = "code-9", state }))).ShouldBe("state-invalid");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSamePersonCannotConnectTheSameBankTwice_ButCanReconnect()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var first = await host.ActivateConnectorAsync(browser, "Primero");
        var second = await host.ActivateConnectorAsync(browser, "Segundo");
        await FollowBankRedirectAsync(browser, CallbackPath(await StartAsync(host, browser, first)));
        var connectionId = await OneConnectionAsync(host);

        // Through the same connector or another one: the bank lets a person have one active authorisation.
        (await ProblemAsync(await browser.PostAsync("/api/bank-connections", Connect(first)))).ShouldBe("connection-exists");
        (await ProblemAsync(await browser.PostAsync("/api/bank-connections", Connect(second)))).ShouldBe("connection-exists");

        // Reconnecting keeps the same connection, takes the new session and queues a new import.
        var reconnect = await browser.PostAsync($"/api/bank-connections/{connectionId}/reconnect");
        reconnect.StatusCode.ShouldBe(HttpStatusCode.OK);
        var callback = await FollowBankRedirectAsync(browser, CallbackPath(host.SentState(), "code-2"));

        LocationOf(callback).ShouldBe($"{Origin}/banks/{connectionId}");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM bank_connections WHERE aspsp_name <> 'Fixture Bank'")).ShouldBe(1);
        (await host.Database.ScalarAsync<string>($"SELECT eb_session_id FROM bank_connections WHERE id = '{connectionId}'")).ShouldBe("sess-2");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM bank_accounts")).ShouldBe(1 + 2); // the family fixture's two plus the one connected
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_runs WHERE trigger = 'Callback'")).ShouldBe(2);
        (await host.Database.ScalarAsync<string>("SELECT string_agg(action, ',' ORDER BY at) FROM audit_log WHERE action IN ('bank.connected', 'bank.reconnected')")).ShouldBe("bank.connected,bank.reconnected");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AConnectorWithNoCapacityLeft_RefusesAnotherBank_AndAMemberCannotUseSomebodyElsesConnector()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var member = await host.SignInAsync(family.MemberUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(browser, capacity: 1);
        await FollowBankRedirectAsync(browser, CallbackPath(await StartAsync(host, browser, connector)));

        (await ProblemAsync(await browser.PostAsync("/api/bank-connections", Connect(connector, "Banco Ficticio")))).ShouldBe("connector-full");
        (await ProblemAsync(await member.PostAsync("/api/bank-connections", Connect(connector, "Banco Ficticio")))).ShouldBe("not-connector-owner");
        (await member.GetAsync($"/api/banks/aspsps?connectorId={connector}&country=ES")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var connectors = (await TestBrowser.ReadJsonAsync(await browser.GetAsync("/api/connectors"))).EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == connector);
        connectors.GetProperty("accountsUsed").GetInt32().ShouldBe(1);
        connectors.GetProperty("accountsFree").GetInt32().ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ABankMustExistAndAcceptTheTypeOfCustomer()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(browser);

        (await ProblemAsync(await browser.PostAsync("/api/bank-connections", Connect(connector, "No Such Bank")))).ShouldBe("unknown-bank");
        (await ProblemAsync(await browser.PostAsync("/api/bank-connections", Connect(connector, "Banco Ficticio", "business")))).ShouldBe("unknown-bank"); // personal only
        (await ProblemAsync(await browser.PostAsync("/api/bank-connections", Connect(connector, psuType: "alien")))).ShouldBe("invalid-connection");

        var banks = (await TestBrowser.ReadJsonAsync(await browser.GetAsync($"/api/banks/aspsps?connectorId={connector}&country=ES"))).EnumerateArray().ToList();
        banks.Select(b => b.GetProperty("name").GetString()).ShouldBe(["Banco Ficticio", "Mock ASPSP"]);
        banks[1].GetProperty("maximumConsentDays").GetInt32().ShouldBe(180);
        banks[0].GetProperty("requiresPsuHeaders").GetBoolean().ShouldBeTrue();

        // The list is kept for an hour: asking again does not ask the bank again.
        await browser.GetAsync($"/api/banks/aspsps?connectorId={connector}&country=ES");
        host.Calls("GET", "/aspsps").ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnAccountTwoFamilyMembersConnect_IsOneAccount_ImportedOnce()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var member = await host.SignInAsync(family.MemberUserId, family.TenantId);
        var ownersConnector = await host.ActivateConnectorAsync(owner, "Del dueño");
        var membersConnector = await host.ActivateConnectorAsync(member, "De ella");

        // The same joint account shows up in both sessions (same identification hash), the second time next to a private one.
        host.Intercept(r => r is { Method: "POST", Path: "/sessions" }
            ? FakeResponse.Ok(BankingTestHost.SessionJson(host.Calls("POST", "/sessions") == 1 ? "sess-1" : "sess-2", host.Calls("POST", "/sessions") == 1 ? ["JOINT"] : ["JOINT", "HERS"]))
            : null);
        await FollowBankRedirectAsync(owner, CallbackPath(await StartAsync(host, owner, ownersConnector)));
        var secondState = await StartAsync(host, member, membersConnector, "Mock ASPSP");
        var callback = await FollowBankRedirectAsync(member, CallbackPath(secondState));

        callback.Headers.Location!.ToString().ShouldStartWith($"{Origin}/banks/");
        var ownersConnection = await host.Database.ScalarAsync<Guid>($"SELECT id FROM bank_connections WHERE owner_user_id = '{family.OwnerUserId}' AND aspsp_name <> 'Fixture Bank'");
        var membersConnection = await host.Database.ScalarAsync<Guid>($"SELECT id FROM bank_connections WHERE owner_user_id = '{family.MemberUserId}' AND aspsp_name <> 'Fixture Bank'");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM bank_accounts WHERE eb_identification_hash IN ('JOINT', 'HERS')")).ShouldBe(2);
        // The joint account stays imported through the first connection and is only linked from the second; her private one is imported through hers.
        (await host.Database.ScalarAsync<Guid>("SELECT bank_connection_id FROM bank_accounts WHERE eb_identification_hash = 'JOINT'")).ShouldBe(ownersConnection);
        (await host.Database.ScalarAsync<Guid>("SELECT bank_connection_id FROM bank_accounts WHERE eb_identification_hash = 'HERS'")).ShouldBe(membersConnection);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM bank_connection_accounts l JOIN bank_accounts a ON a.id = l.bank_account_id WHERE a.eb_identification_hash = 'JOINT'")).ShouldBe(2);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM bank_account_holders h JOIN bank_accounts a ON a.id = h.bank_account_id WHERE a.eb_identification_hash = 'JOINT'")).ShouldBe(1);
        (await host.Database.ScalarAsync<string>("SELECT (details->>'duplicates') FROM audit_log WHERE action = 'bank.connected' ORDER BY at DESC LIMIT 1")).ShouldBe("1");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task RevokingAConnection_EndsItAtTheBank_KeepsTheData_AndOnlyItsOwnerOrAnOwnerMayDoIt()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var member = await host.SignInAsync(family.MemberUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(member);
        await FollowBankRedirectAsync(member, CallbackPath(await StartAsync(host, member, connector)));
        var connectionId = await OneConnectionAsync(host);
        var stranger = await host.SignInAsync(family.MemberUserId, family.TenantId); // same person, second device: still the owner of the connection

        // A bank that is down: the connection stays active so the person can try again.
        host.Intercept(r => r is { Method: "DELETE" } ? FakeResponse.Error(503, "ASPSP_ERROR") : null);
        var failed = await member.DeleteAsync($"/api/bank-connections/{connectionId}");
        failed.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await ProblemAsync(failed)).ShouldBe("revoke-failed");
        (await host.Database.ScalarAsync<string>($"SELECT status FROM bank_connections WHERE id = '{connectionId}'")).ShouldBe("Active");

        host.Intercept(_ => null);
        (await owner.DeleteAsync($"/api/bank-connections/{connectionId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent); // the family Owner may
        host.Calls("DELETE", "/sessions/sess-1").ShouldBeGreaterThan(0);
        (await host.Database.ScalarAsync<string>($"SELECT status FROM bank_connections WHERE id = '{connectionId}'")).ShouldBe("Revoked");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM bank_accounts")).ShouldBe(3); // the data stays
        (await stranger.DeleteAsync($"/api/bank-connections/{connectionId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent); // already revoked: nothing to do
        var list = (await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/bank-connections"))).EnumerateArray().Single(c => c.GetProperty("aspspName").GetString() == "Mock ASPSP");
        list.GetProperty("status").GetString().ShouldBe("Revoked");
        list.GetProperty("canRevoke").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMemberWhoDoesNotOwnTheConnection_CannotRevokeOrReconnectIt()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var other = await TenantTestData.CreateFamilyAsync(host.Database, "other");
        var member = await host.SignInAsync(family.MemberUserId, family.TenantId);
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var outsider = await host.SignInAsync(other.OwnerUserId, other.TenantId);
        var connector = await host.ActivateConnectorAsync(owner);
        await FollowBankRedirectAsync(owner, CallbackPath(await StartAsync(host, owner, connector)));
        var connectionId = await OneConnectionAsync(host);

        (await member.DeleteAsync($"/api/bank-connections/{connectionId}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.PostAsync($"/api/bank-connections/{connectionId}/reconnect")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await outsider.DeleteAsync($"/api/bank-connections/{connectionId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await outsider.PostAsync($"/api/bank-connections/{connectionId}/reconnect")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        // The other family's own fixture connection is all they see.
        (await TestBrowser.ReadJsonAsync(await outsider.GetAsync("/api/bank-connections"))).EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).ShouldNotContain(connectionId);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EightSimultaneousCallbacksWithTheSameState_ConnectOnce_AndNoneAnswersWithAnError()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var state = await StartAsync(host, browser, await host.ActivateConnectorAsync(browser));
        // A bank page that fires its redirect several times: each arrives with its own copy of the person's session.
        var tabs = new List<TestBrowser>();
        for (var tab = 0; tab < 8; tab++)
        {
            tabs.Add(await host.SignInAsync(family.OwnerUserId, family.TenantId));
        }

        var responses = await Task.WhenAll(tabs.Select(tab => FollowBankRedirectAsync(tab, CallbackPath(state))));

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Found, "a callback that lost the race must still end in a redirect, not an error page");
        responses.Count(r => LocationOf(r).StartsWith($"{Origin}/banks/", StringComparison.Ordinal) && !LocationOf(r).Contains("error=", StringComparison.Ordinal)).ShouldBe(1);
        responses.Count(r => LocationOf(r) == $"{Origin}/banks?error=state_invalid").ShouldBe(7);
        host.Calls("POST", "/sessions").ShouldBe(1);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM bank_connections WHERE aspsp_name <> 'Fixture Bank'")).ShouldBe(1);
    }
}
