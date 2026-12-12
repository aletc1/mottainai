using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mottainai.IntegrationTests.EnableBanking;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Banking;

[Collection(PostgresCollectionDefinition.Name)]
public class ConnectorTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => await TestBrowser.ReadJsonAsync(response);

    private static async Task<string> ProblemAsync(HttpResponseMessage response) => (await JsonAsync(response)).GetProperty("title").GetString()!;

    private static async Task<Guid> CreateConnectorAsync(TestBrowser browser, string name = "Mi conector", int? capacity = null)
    {
        var response = await browser.PostAsync("/api/connectors", new { name, capacity });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return (await JsonAsync(response)).GetProperty("id").GetGuid();
    }

    /// <summary>The whole wizard up to the Control Panel step: the key exists and its public certificate is what the person uploads.</summary>
    private static async Task<string> GenerateKeyAsync(TestBrowser browser, Guid connectorId)
    {
        (await browser.PostAsync($"/api/connectors/{connectorId}/key")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var certificate = await browser.GetAsync($"/api/connectors/{connectorId}/certificate");
        certificate.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await certificate.Content.ReadAsStringAsync(Ct);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMemberCreatesAConnector_EveryoneInTheFamilySeesIt_ButTheOtherFamilyDoesNot()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var a = await TenantTestData.CreateFamilyAsync(host.Database, "fam-a");
        var b = await TenantTestData.CreateFamilyAsync(host.Database, "fam-b");
        var member = await host.SignInAsync(a.MemberUserId, a.TenantId);
        var owner = await host.SignInAsync(a.OwnerUserId, a.TenantId);
        var other = await host.SignInAsync(b.OwnerUserId, b.TenantId);

        var id = await CreateConnectorAsync(member, "Conector de Ana", capacity: 3);

        var seenByOwner = (await JsonAsync(await owner.GetAsync("/api/connectors"))).EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == id);
        seenByOwner.GetProperty("name").GetString().ShouldBe("Conector de Ana");
        seenByOwner.GetProperty("status").GetString().ShouldBe("PendingKey");
        seenByOwner.GetProperty("accountCapacity").GetInt32().ShouldBe(3);
        seenByOwner.GetProperty("accountsFree").GetInt32().ShouldBe(3);
        seenByOwner.GetProperty("ownerUserId").GetGuid().ShouldBe(a.MemberUserId);
        seenByOwner.GetProperty("isMine").GetBoolean().ShouldBeFalse();
        seenByOwner.GetProperty("canDelete").GetBoolean().ShouldBeTrue(); // the family Owner may delete anybody's

        (await JsonAsync(await other.GetAsync("/api/connectors"))).EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).ShouldNotContain(id);
        (await other.PostAsync($"/api/connectors/{id}/key")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await other.DeleteAsync($"/api/connectors/{id}?data=keep")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheWizard_GeneratesAKey_ValidatesTheApplicationId_AndActivatesTheConnector()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var id = await CreateConnectorAsync(browser);

        var certificate = await GenerateKeyAsync(browser, id);
        certificate.ShouldStartWith("-----BEGIN CERTIFICATE-----");
        certificate.ShouldNotContain("PRIVATE");
        Directory.GetFiles(host.KeyDirectory, "eb-*.pem").Length.ShouldBe(1);
        (await JsonAsync(await browser.GetAsync("/api/connectors"))).EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == id).GetProperty("status").GetString().ShouldBe("PendingValidation");

        host.RegisterApplication("11111111-aaaa-bbbb-cccc-222222222222", certificate);
        var validated = await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = "11111111-aaaa-bbbb-cccc-222222222222" });

        validated.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(validated)).GetProperty("status").GetString().ShouldBe("Active");
        host.Bank.Requests.Single(r => r.Path == "/application").Header("authorization")!.ShouldStartWith("Bearer ");
        (await host.Database.ScalarAsync<string>($"SELECT eb_app_id FROM eb_applications WHERE id = '{id}'")).ShouldBe("11111111-aaaa-bbbb-cccc-222222222222");
        (await host.Database.ScalarAsync<string>("SELECT string_agg(action, ',' ORDER BY at) FROM audit_log WHERE action LIKE 'connector.%'"))
            .ShouldBe("connector.created,connector.key_created,connector.validated");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Validation_ExplainsWhatIsWrong_AndLetsThePersonTryAgain()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var id = await CreateConnectorAsync(browser);
        var certificate = await GenerateKeyAsync(browser, id);

        // A wrong application id: Enable Banking answers 403.
        var wrongId = await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = "no-such-application" });
        wrongId.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemAsync(wrongId)).ShouldBe("wrong-application-id");

        // The right id, but another certificate was uploaded: 401.
        using var other = RSA.Create(2048);
        host.RegisterApplication("app-with-another-key", CertificateOf(other));
        (await ProblemAsync(await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = "app-with-another-key" }))).ShouldBe("key-mismatch");

        // Registered correctly, but the redirect URL was not added in the Control Panel.
        host.RegisterApplication("app-without-redirect", certificate);
        host.Bank.Route = request => FakeResponse.Ok(BankingTestHost.ApplicationJson(request, "https://elsewhere.test/banking/callback"));
        (await ProblemAsync(await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = "app-without-redirect" }))).ShouldBe("redirect-url-not-registered");

        // An application that is not active yet.
        host.Bank.Route = request => FakeResponse.Ok(BankingTestHost.ApplicationJson(request, BankingTestHost.CallbackUrl, active: false));
        (await ProblemAsync(await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = "app-without-redirect" }))).ShouldBe("connector-not-active");

        (await ProblemAsync(await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = "bad id!" }))).ShouldBe("invalid-application-id");
        (await host.Database.ScalarAsync<string>($"SELECT status FROM eb_applications WHERE id = '{id}'")).ShouldBe("PendingValidation");

        // Once everything is right it works, with the same connector.
        host.Bank.Route = request => FakeResponse.Ok(BankingTestHost.ApplicationJson(request, BankingTestHost.CallbackUrl));
        (await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = "app-without-redirect" })).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnActiveConnector_KeepsItsApplicationId_WhenSomeoneValidatesAnother()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var id = await host.ActivateConnectorAsync(browser);
        var original = await host.Database.ScalarAsync<string>($"SELECT eb_app_id FROM eb_applications WHERE id = '{id}'");

        // A typo or another application id must not replace the one the live connections are signed for, and must not even be stored.
        (await ProblemAsync(await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = "another-application-id" }))).ShouldBe("connector-not-pending");
        (await host.Database.ScalarAsync<string>($"SELECT eb_app_id || '/' || status FROM eb_applications WHERE id = '{id}'")).ShouldBe($"{original}/Active");

        // The same id can be checked again.
        (await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = original })).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASandboxApplication_IsRefusedWhereSandboxIsNotAllowed()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres, allowSandbox: false);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var id = await CreateConnectorAsync(browser);
        host.RegisterApplication("sandbox-app", await GenerateKeyAsync(browser, id));

        (await ProblemAsync(await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = "sandbox-app" }))).ShouldBe("not-production");

        (await host.Database.ScalarAsync<string>($"SELECT status FROM eb_applications WHERE id = '{id}'")).ShouldBe("PendingValidation");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OnlyTheConnectorsOwnerSetsItUp_ButAFamilyOwnerMayDeleteIt()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var member = await host.SignInAsync(family.MemberUserId, family.TenantId);
        var id = await CreateConnectorAsync(member);

        // The family Owner is not the connector's owner: no key, certificate or validation on somebody else's connector.
        (await ProblemAsync(await owner.PostAsync($"/api/connectors/{id}/key"))).ShouldBe("not-connector-owner");
        await GenerateKeyAsync(member, id);
        (await owner.GetAsync($"/api/connectors/{id}/certificate")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await owner.PostAsync($"/api/connectors/{id}/validate", new { applicationId = "whatever-id" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // A plain member cannot delete the family Owner's connector, but can delete their own.
        var ownersConnector = await CreateConnectorAsync(owner, "Del dueño");
        (await member.DeleteAsync($"/api/connectors/{ownersConnector}?data=keep")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await owner.DeleteAsync($"/api/connectors/{id}?data=keep")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await member.DeleteAsync($"/api/connectors/{ownersConnector}?data=keep")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        Directory.GetFiles(host.KeyDirectory, "eb-*.pem").ShouldBeEmpty(); // the key went with the connector
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnExistingPrivateKey_CanBeImportedInsteadOfGenerated()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var id = await CreateConnectorAsync(browser);
        using var existing = RSA.Create(2048);

        (await ProblemAsync(await browser.PostFileAsync($"/api/connectors/{id}/key/import", "file", "key.pem", Encoding.ASCII.GetBytes("not a key")))).ShouldBe("invalid-key");
        (await ProblemAsync(await browser.PostFileAsync($"/api/connectors/{id}/key/import", "file", "key.pem", Encoding.ASCII.GetBytes(existing.ExportRSAPublicKeyPem())))).ShouldBe("invalid-key");
        (await ProblemAsync(await browser.PostFileAsync($"/api/connectors/{id}/key/import", "file", "key.pem", new byte[20_000]))).ShouldBe("invalid-key");

        var imported = await browser.PostFileAsync($"/api/connectors/{id}/key/import", "file", "key.pem", Encoding.ASCII.GetBytes(existing.ExportPkcs8PrivateKeyPem()));
        imported.StatusCode.ShouldBe(HttpStatusCode.OK);

        // The certificate offered carries the same public key, and the JWT is signed with the imported one: the fake bank verifies it against that key.
        var certificate = await (await browser.GetAsync($"/api/connectors/{id}/certificate")).Content.ReadAsStringAsync(Ct);
        host.RegisterApplication("imported-key-app", certificate);
        (await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = "imported-key-app" })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ProblemAsync(await browser.PostFileAsync($"/api/connectors/{id}/key/import", "file", "key.pem", Encoding.ASCII.GetBytes(existing.ExportPkcs8PrivateKeyPem())))).ShouldBe("key-exists");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Deleting_RequiresTheChoiceOfKeepingOrDeletingTheData()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var id = await CreateConnectorAsync(browser);

        (await browser.DeleteAsync($"/api/connectors/{id}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await browser.DeleteAsync($"/api/connectors/{id}?data=maybe")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task DeletingAConnector_RevokesItsSessions_DeletesItsKey_AndKeepsTheDataWhenAsked()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var (connectorId, connectionId, accountId) = await ActiveConnectorWithDataAsync(host, browser, family, "sess-1");
        host.Bank.Route = request => request.Method == "DELETE" && request.Path == "/sessions/sess-1" ? FakeResponse.Ok("{}") : FakeResponse.Error(404, "NOT_FOUND");

        (await browser.DeleteAsync($"/api/connectors/{connectorId}?data=keep")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        host.Bank.Requests.Count(r => r.Method == "DELETE" && r.Path == "/sessions/sess-1").ShouldBe(1);
        Directory.GetFiles(host.KeyDirectory, "eb-*.pem").ShouldBeEmpty();
        (await host.Database.ScalarAsync<string>($"SELECT status FROM eb_applications WHERE id = '{connectorId}'")).ShouldBe("Deleted");
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM eb_applications WHERE id = '{connectorId}' AND eb_app_id IS NULL AND public_certificate_pem IS NULL AND key_vault_key_name IS NULL")).ShouldBe(1);
        (await host.Database.ScalarAsync<string>($"SELECT status FROM bank_connections WHERE id = '{connectionId}'")).ShouldBe("Revoked");
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id = '{accountId}'")).ShouldBe(1);
        (await JsonAsync(await browser.GetAsync("/api/connectors"))).EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).ShouldNotContain(connectorId);
        (await host.Database.ScalarAsync<string>("SELECT details->>'dataDeleted' || '/' || (details->>'revoked') FROM audit_log WHERE action = 'connector.deleted'")).ShouldBe("false/1");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task DeletingAConnectorAndItsData_RemovesEverythingItImported_ButNotAnAccountAnotherConnectorAlsoReaches()
    {
        await using var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var (connectorId, connectionId, ownAccount) = await ActiveConnectorWithDataAsync(host, browser, family, "sess-own");

        // A joint account the family's other connector also grants: it is imported through this connector's connection but linked to both.
        Guid jointAccount, otherConnection;
        using (host.Database.AsTenant(family.TenantId))
        {
            await using var db = host.Database.NewContext();
            var joint = TenantTestData.NewAccount(connectionId, "hash-shared");
            db.BankAccounts.Add(joint);
            await db.SaveChangesAsync(Ct);
            var other = new BankConnection { EbApplicationId = family.EbApplicationId, OwnerUserId = family.MemberUserId, AspspName = "Mock ASPSP", AspspCountry = "ES", Status = ConnectionStatus.Active, EbSessionId = "sess-other" };
            db.BankConnections.Add(other);
            await db.SaveChangesAsync(Ct);
            db.BankConnectionAccounts.AddRange(
                new BankConnectionAccount { BankConnectionId = connectionId, BankAccountId = joint.Id, EbAccountUid = "uid-through-first" },
                new BankConnectionAccount { BankConnectionId = other.Id, BankAccountId = joint.Id, EbAccountUid = "uid-through-second" });
            db.Transactions.Add(TenantTestData.NewTransaction(joint.Id, "joint-1", -5m, new DateOnly(2026, 12, 3)));
            await db.SaveChangesAsync(Ct);
            jointAccount = joint.Id;
            otherConnection = other.Id;
        }

        host.Bank.Route = request => request.Method == "DELETE" ? FakeResponse.Ok("{}") : FakeResponse.Error(404, "NOT_FOUND");
        (await browser.DeleteAsync($"/api/connectors/{connectorId}?data=delete")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM eb_applications WHERE id = '{connectorId}'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM bank_connections WHERE id = '{connectionId}'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM bank_accounts WHERE id = '{ownAccount}'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id = '{ownAccount}'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe(0);

        // The joint account survives and is now imported through the other connection, with that connection's uid.
        (await host.Database.ScalarAsync<string>($"SELECT bank_connection_id::text || '/' || eb_account_uid FROM bank_accounts WHERE id = '{jointAccount}'")).ShouldBe($"{otherConnection}/uid-through-second");
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id = '{jointAccount}'")).ShouldBe(1);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM bank_connection_accounts WHERE bank_account_id = '{jointAccount}'")).ShouldBe(1);
    }

    /// <summary>A validated connector (a real key, registered at the fake bank) with one connection, one account and one transaction.</summary>
    private static async Task<(Guid ConnectorId, Guid ConnectionId, Guid AccountId)> ActiveConnectorWithDataAsync(BankingTestHost host, TestBrowser browser, Family family, string sessionId)
    {
        var connectorId = await CreateConnectorAsync(browser);
        host.RegisterApplication($"app-{connectorId:N}", await GenerateKeyAsync(browser, connectorId));
        (await browser.PostAsync($"/api/connectors/{connectorId}/validate", new { applicationId = $"app-{connectorId:N}" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var scope = host.Database.AsTenant(family.TenantId);
        await using var db = host.Database.NewContext();
        var connection = new BankConnection { EbApplicationId = connectorId, OwnerUserId = family.OwnerUserId, AspspName = "Mock ASPSP", AspspCountry = "ES", Status = ConnectionStatus.Active, EbSessionId = sessionId };
        db.BankConnections.Add(connection);
        await db.SaveChangesAsync(Ct);
        var account = TenantTestData.NewAccount(connection.Id, $"hash-{connectorId:N}");
        db.BankAccounts.Add(account);
        await db.SaveChangesAsync(Ct);
        db.BankConnectionAccounts.Add(new BankConnectionAccount { BankConnectionId = connection.Id, BankAccountId = account.Id, EbAccountUid = $"uid-{sessionId}" });
        db.Transactions.Add(TenantTestData.NewTransaction(account.Id, $"ref-{sessionId}", -10m, new DateOnly(2026, 12, 2)));
        var run = new SyncRun { BankConnectionId = connection.Id, Trigger = SyncTrigger.Callback, StartedAt = DateTimeOffset.UtcNow, Status = SyncRunStatus.Succeeded };
        db.SyncRuns.Add(run);
        await db.SaveChangesAsync(Ct);
        db.SyncRunAccounts.Add(new SyncRunAccount { SyncRunId = run.Id, BankAccountId = account.Id, Status = SyncRunStatus.Succeeded, StartedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(Ct);

        return (connectorId, connection.Id, account.Id);
    }

    private static string CertificateOf(RSA key)
    {
        var request = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=other", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(30));

        return certificate.ExportCertificatePem();
    }
}
