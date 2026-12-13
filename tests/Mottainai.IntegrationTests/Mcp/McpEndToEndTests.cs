using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Mottainai.IntegrationTests.EnableBanking;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Mcp;

/// <summary>The whole journey a person has with Claude, through the official MCP client against the real host; and what must never leak while it happens.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class McpEndToEndTests(PostgresFixture postgres)
{
    private const string SentinelDescription = "SENTINEL-DESC-7f3a Pago a MARIA";
    private const string SentinelCounterparty = "SENTINEL-CPTY-91bc";

    [Fact]
    [Trait("Category", "Integration")]
    public async Task FromConsentToRevocation_SearchProposeApplyUndo_ThenTheConnectionIsCutOff()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        await rig.NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var pay = await rig.Family.AddTransactionAsync(SentinelDescription, -900m, "2026-03-28", counterparty: SentinelCounterparty);
        var groceries = await rig.Family.AddTransactionAsync("Compra Mercadona", -62.40m, "2026-03-29");

        // Discover, search, propose.
        (await rig.Client!.ListToolsAsync(cancellationToken: McpRig.Ct)).Count.ShouldBe(25);
        var found = await rig.JsonAsync("search_transactions", new() { ["text"] = "MARIA" });
        var foundId = found.GetProperty("items")[0].GetProperty("id").GetGuid();
        foundId.ShouldBe(pay);
        var draft = await rig.JsonAsync("propose_reclassification", new() { ["transactionIds"] = new[] { foundId }, ["setCategoryPath"] = "Housekeeping/Salary" });
        var changeSetId = draft.GetProperty("changeSet").GetProperty("id").GetGuid();
        (await rig.Family.TransactionAsync(pay)).CategoryId.ShouldBeNull("nothing moves before apply");

        // Apply, check the totals, undo.
        await rig.JsonAsync("apply_change_set", new() { ["id"] = changeSetId });
        var summary = await rig.JsonAsync("spending_summary", new() { ["path"] = "Housekeeping", ["from"] = "2026-01-01", ["to"] = "2026-12-31" });
        summary.GetProperty("totals")[0].GetProperty("total").GetDecimal().ShouldBe(-900m);
        await rig.JsonAsync("undo_change_set", new() { ["id"] = changeSetId });
        (await rig.Family.TransactionAsync(pay)).CategoryId.ShouldBeNull();
        (await rig.Family.TransactionAsync(groceries)).CategoryId.ShouldBeNull();

        // The person disconnects Claude from Account → Connected apps.
        var apps = await TestBrowser.ReadJsonAsync(await rig.Browser.GetAsync("/api/account/connected-apps"));
        (await rig.Browser.PostAsync($"/api/account/connected-apps/{apps[0].GetProperty("id").GetString()}/revoke")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var cutOff = await Should.ThrowAsync<Exception>(async () => await rig.Client.CallToolAsync("list_accounts", cancellationToken: McpRig.Ct));
        cutOff.ShouldBeAssignableTo<Exception>();
        (await Should.ThrowAsync<Exception>(async () => await McpTestClient.ConnectAsync(rig.Host, rig.Tokens!.AccessToken))).ShouldNotBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task NothingFinancial_NorAnyToken_EverReachesTheLogs()
    {
        var logs = new CapturingLoggerProvider();
        await using var rig = await McpRig.CreateAsync(postgres, loggerProvider: logs);
        await rig.NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var pay = await rig.Family.AddTransactionAsync(SentinelDescription, -1234.56m, "2026-03-28", counterparty: SentinelCounterparty);

        // Happy paths, refusals, an unexpected failure shape and bad tokens.
        await rig.JsonAsync("search_transactions", new() { ["text"] = "SENTINEL" });
        await rig.JsonAsync("get_transaction", new() { ["id"] = pay });
        var draft = await rig.JsonAsync("propose_reclassification", new() { ["transactionIds"] = new[] { pay }, ["setCategoryPath"] = "Housekeeping/Salary" });
        await rig.JsonAsync("apply_change_set", new() { ["id"] = draft.GetProperty("changeSet").GetProperty("id").GetGuid() });
        await rig.RefusalAsync("search_transactions", new() { ["categoryPath"] = "Missing/" + SentinelCounterparty });
        await rig.RefusalAsync("get_transaction", new() { ["id"] = Guid.NewGuid() });
        using (var http = rig.Host.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri(AuthTestHost.Origin), AllowAutoRedirect = false }))
        {
            using var bad = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = new StringContent("{ not json " + SentinelDescription, Encoding.UTF8, "application/json") };
            bad.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "eyJhbGciOiJIUzI1NiJ9.garbage.garbage");
            (await http.SendAsync(bad, McpRig.Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var everything = string.Join("\n", logs.Entries);
        everything.ShouldNotBeEmpty();
        foreach (var forbidden in new[] { "SENTINEL", "1234.56", "1234,56", "MARIA", rig.Tokens!.AccessToken, rig.Tokens.RefreshToken!, "eyJhbGciOiJIUzI1NiJ9" })
        {
            everything.ShouldNotContain(forbidden, Case.Sensitive);
        }
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    [Trait("Category", "Integration")]
    public async Task ErrorBodies_OnMcpAndOauth_NeverEchoATokenOrAStackTrace_InAnyEnvironment(string environment)
    {
        var database = await TestDatabase.CreateAsync(postgres);
        await using var factory = new MottainaiWebApplicationFactory(environment, database.ConnectionString, settings: new Dictionary<string, string?> { ["Auth:PublicOrigin"] = AuthTestHost.Origin });
        using var http = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri(AuthTestHost.Origin), AllowAutoRedirect = false });
        const string secretToken = "eyJSECRET.TOKEN.VALUE";

        var requests = new List<HttpRequestMessage>
        {
            Request(HttpMethod.Post, "/mcp", "{ definitely not json", secretToken),
            Request(HttpMethod.Get, "/mcp", null, secretToken),
            Request(HttpMethod.Post, "/oauth/token", "grant_type=authorization_code&code=" + secretToken, null, "application/x-www-form-urlencoded"),
            Request(HttpMethod.Post, "/oauth/register", "{ nope", null),
            Request(HttpMethod.Get, "/oauth/authorize?client_id=x&redirect_uri=" + secretToken, null, null),
            Request(HttpMethod.Get, "/api/members", null, secretToken),
        };

        foreach (var request in requests)
        {
            var response = await http.SendAsync(request, McpRig.Ct);
            var body = await response.Content.ReadAsStringAsync(McpRig.Ct);
            var headers = response.Headers.ToString();

            ((int)response.StatusCode).ShouldBeInRange(400, 499, request.RequestUri + " " + body);
            body.ShouldNotContain(secretToken, Case.Insensitive, request.RequestUri!.ToString());
            headers.ShouldNotContain(secretToken, Case.Insensitive);
            body.ShouldNotContain("   at ", Case.Sensitive, "a stack trace");
            body.ShouldNotContain("Exception", Case.Sensitive);
            body.ShouldNotContain("Bearer ey", Case.Insensitive);
        }
    }

    private static HttpRequestMessage Request(HttpMethod method, string path, string? body, string? bearer, string contentType = "application/json")
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, contentType);
        }

        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        return request;
    }
}
