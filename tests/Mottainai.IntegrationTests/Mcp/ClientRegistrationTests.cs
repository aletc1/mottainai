using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Infrastructure.OAuth;
using OpenIddict.Abstractions;

namespace Mottainai.IntegrationTests.Mcp;

/// <summary>How a client becomes known: a published metadata document fetched with every guard on, or dynamic registration. The fetch is stubbed, never the network.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class ClientRegistrationTests(PostgresFixture postgres)
{
    private const string ClaudeClientId = "https://claude.ai/oauth/mcp-oauth-client-metadata";
    private const string ClaudeRedirect = "https://claude.ai/api/mcp/auth_callback";

    private sealed class StubMetadataServer : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        public int Fetches { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Fetches++;
            return Task.FromResult(Respond(request));
        }

        public static HttpResponseMessage Json(string body, string mediaType = "application/json", Action<HttpResponseMessage>? tweak = null)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, mediaType) };
            tweak?.Invoke(response);
            return response;
        }
    }

    private sealed record Setup(AuthTestHost Host, Family Family, TestBrowser Browser, OAuthTestClient Client, StubMetadataServer Metadata) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Host.DisposeAsync();
    }

    private async Task<Setup> NewSetupAsync()
    {
        var stub = new StubMetadataServer { Respond = _ => StubMetadataServer.Json(Doc()) };
        var host = await AuthTestHost.CreateAsync(postgres, configureServices: services =>
            services.AddHttpClient(ClientIdMetadataDocumentResolver.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => stub));
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, family.OwnerUserId, family.TenantId);
        return new Setup(host, family, browser, new OAuthTestClient(host), stub);
    }

    private static string Doc(string? clientId = null, string extra = "") =>
        $$"""
        {
          "client_id": "{{clientId ?? ClaudeClientId}}",
          "client_name": "Claude",
          "redirect_uris": ["{{ClaudeRedirect}}"],
          "grant_types": ["authorization_code", "refresh_token", "urn:ietf:params:oauth:grant-type:jwt-bearer"],
          "response_types": ["code"],
          "token_endpoint_auth_method": "none"{{extra}}
        }
        """;

    private static async Task<HttpResponseMessage> AuthorizeAsync(Setup s, string clientId = ClaudeClientId, bool consent = true)
    {
        if (consent)
        {
            await s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId, clientId: clientId, redirectUri: ClaudeRedirect);
        }

        return await s.Browser.GetAsync(s.Client.AuthorizeUrl(clientId: clientId, redirectUri: ClaudeRedirect));
    }

    private static string Reason(HttpResponseMessage response, string body) =>
        (response.Headers.Location?.ToString() ?? string.Empty) + body;

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APublishedMetadataDocument_RegistersTheClient_AndTheWholeFlowWorks()
    {
        await using var s = await NewSetupAsync();

        var response = await AuthorizeAsync(s);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldStartWith(ClaudeRedirect + "?code=");
        var code = System.Web.HttpUtility.ParseQueryString(response.Headers.Location.Query)["code"]!;
        var token = await s.Client.ExchangeCodeAsync(code, ClaudeClientId, ClaudeRedirect);
        token.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await OAuthTestClient.ReadTokensAsync(token)).RefreshToken.ShouldNotBeNull("the document registers every scope, offline_access included");
        s.Metadata.Fetches.ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheDocumentIsCached_SoASecondAuthorizationDoesNotFetchAgain()
    {
        await using var s = await NewSetupAsync();

        await AuthorizeAsync(s);
        await AuthorizeAsync(s);

        s.Metadata.Fetches.ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AHostThatIsNotAllowed_IsNeverFetched()
    {
        await using var s = await NewSetupAsync();

        var response = await AuthorizeAsync(s, "https://evil.test/oauth/metadata");

        response.Headers.Location?.ToString().ShouldNotContain("code=");
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("client-id-host-not-allowed");
        s.Metadata.Fetches.ShouldBe(0);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("https://claude.ai/")]
    [InlineData("https://claude.ai")]
    [InlineData("http://claude.ai/oauth/meta")]
    [InlineData("https://claude.ai/oauth/meta#fragment")]
    [InlineData("https://user@claude.ai/oauth/meta")]
    public async Task AClientIdThatIsNotAnHttpsDocumentUrl_IsNotFetched(string clientId)
    {
        await using var s = await NewSetupAsync();

        var response = await AuthorizeAsync(s, clientId);

        response.Headers.Location?.ToString().ShouldNotContain("code=");
        s.Metadata.Fetches.ShouldBe(0);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("not-json", "application/json", "metadata-document-invalid-json")]
    [InlineData("{}", "text/html", "metadata-document-not-json")]
    [InlineData("""{"client_id":"https://claude.ai/other","client_name":"x","redirect_uris":["https://claude.ai/cb"]}""", "application/json", "metadata-document-client-id-mismatch")]
    [InlineData("""{"client_id":"https://claude.ai/oauth/mcp-oauth-client-metadata","client_name":"x","redirect_uris":["https://claude.ai/cb"],"client_secret":"s"}""", "application/json", "metadata-document-client-secret-not-allowed")]
    [InlineData("""{"client_id":"https://claude.ai/oauth/mcp-oauth-client-metadata","client_name":"x","redirect_uris":["vscode://x/cb"]}""", "application/json", "metadata-document-invalid-redirect-uri")]
    [InlineData("""{"client_id":"https://claude.ai/oauth/mcp-oauth-client-metadata","redirect_uris":["https://claude.ai/cb"]}""", "application/json", "metadata-document-client-name-required")]
    public async Task ABadDocument_RefusesTheClient_WithAFixedReason(string body, string mediaType, string reason)
    {
        await using var s = await NewSetupAsync();
        s.Metadata.Respond = _ => StubMetadataServer.Json(body, mediaType);

        var response = await AuthorizeAsync(s);

        response.Headers.Location?.ToString().ShouldNotContain("code=");
        Reason(response, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain(reason);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARedirectInsteadOfADocument_IsRefused_NeverFollowed()
    {
        await using var s = await NewSetupAsync();
        s.Metadata.Respond = _ => new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("http://169.254.169.254/latest/meta-data") } };

        var response = await AuthorizeAsync(s);

        response.Headers.Location?.ToString().ShouldNotContain("code=");
        s.Metadata.Fetches.ShouldBe(1, "the redirect is a refusal, not a second request");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ADocumentOverTheSizeCap_IsRefused()
    {
        await using var s = await NewSetupAsync();
        s.Metadata.Respond = _ => StubMetadataServer.Json(Doc(extra: ",\"padding\":\"" + new string('a', 70 * 1024) + "\""));

        var response = await AuthorizeAsync(s);

        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("metadata-document-too-large");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnUnreachableHost_IsRefusedWithAFixedReason_AndNothingIsRememberedAgainstClaudesSharedId()
    {
        await using var s = await NewSetupAsync();
        s.Metadata.Respond = _ => throw new HttpRequestException("connection refused: secret-internal-detail");

        var first = await AuthorizeAsync(s);
        var second = await AuthorizeAsync(s);

        var firstBody = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var secondBody = await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        firstBody.ShouldContain("metadata-document-unreachable");
        firstBody.ShouldNotContain("secret-internal-detail");
        secondBody.ShouldContain("metadata-document-unreachable");
        s.Metadata.Fetches.ShouldBe(2, "Claude's own id is shared by every family, so a failure is never remembered against it (other ids are: see the resolver's unit tests)");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ANewClientsBudget_StopsADocumentFloodFromFillingTheTable()
    {
        await using var s = await NewSetupAsync();
        var refused = 0;
        for (var i = 0; i < 40; i++)
        {
            var id = $"https://claude.ai/oauth/flood-{i}";
            s.Metadata.Respond = _ => StubMetadataServer.Json(Doc(id));
            var response = await AuthorizeAsync(s, id);
            if ((await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Contains("budget-exceeded", StringComparison.Ordinal))
            {
                refused++;
            }
        }

        refused.ShouldBeGreaterThan(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARegisteredClientsId_CannotBeTakenOverByADocument()
    {
        await using var s = await NewSetupAsync();
        await OAuthTestClient.RegisterClientAsync(s.Host, ClaudeClientId, ClaudeRedirect);

        var response = await AuthorizeAsync(s);

        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("client-id-already-in-use");
        s.Metadata.Fetches.ShouldBe(0);
    }

    // ---- Dynamic registration ----

    private static async Task<HttpResponseMessage> RegisterAsync(Setup s, string json, string mediaType = "application/json")
    {
        using var client = s.Host.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri(AuthTestHost.Origin), AllowAutoRedirect = false });
        return await client.PostAsync("/oauth/register", new StringContent(json, Encoding.UTF8, mediaType), TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Registration_CreatesAPublicClient_ThatCompletesTheFlow_WithItsExactRedirect()
    {
        await using var s = await NewSetupAsync();

        var response = await RegisterAsync(s, """{"client_name":"MCP Inspector","redirect_uris":["https://inspector.test/oauth/callback"],"grant_types":["authorization_code","refresh_token"],"response_types":["code"],"token_endpoint_auth_method":"none"}""");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var clientId = body.GetProperty("client_id").GetString()!;
        clientId.ShouldStartWith("mcp-");
        body.GetProperty("token_endpoint_auth_method").GetString().ShouldBe("none");
        body.TryGetProperty("client_secret", out _).ShouldBeFalse();

        await s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId, clientId: clientId, redirectUri: "https://inspector.test/oauth/callback");
        var authorize = await s.Browser.GetAsync(s.Client.AuthorizeUrl(clientId: clientId, redirectUri: "https://inspector.test/oauth/callback"));
        authorize.Headers.Location!.ToString().ShouldStartWith("https://inspector.test/oauth/callback?code=");

        var other = await s.Browser.GetAsync(s.Client.AuthorizeUrl(clientId: clientId, redirectUri: "https://inspector.test/oauth/other"));
        other.Headers.Location?.ToString().ShouldNotContain("code=");
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("""{"redirect_uris":["http://evil.test/cb"]}""", "invalid_redirect_uri")]
    [InlineData("""{"redirect_uris":["javascript:alert(1)"]}""", "invalid_redirect_uri")]
    [InlineData("""{"redirect_uris":[]}""", "invalid_redirect_uri")]
    [InlineData("""{"redirect_uris":["https://a.test/cb"],"token_endpoint_auth_method":"client_secret_basic"}""", "invalid_client_metadata")]
    [InlineData("""{"redirect_uris":["https://a.test/cb"],"grant_types":["implicit"]}""", "invalid_client_metadata")]
    [InlineData("""{"redirect_uris":["https://a.test/cb"],"response_types":["token"]}""", "invalid_client_metadata")]
    [InlineData("""{"redirect_uris":["https://a.test/cb"],"scope":"admin"}""", "invalid_client_metadata")]
    [InlineData("""not json""", "invalid_client_metadata")]
    public async Task Registration_RefusesAnythingOutsideTheProfile(string json, string error)
    {
        await using var s = await NewSetupAsync();

        var response = await RegisterAsync(s, json);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain(error);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Registration_NeedsJson_AndHasASizeCap()
    {
        await using var s = await NewSetupAsync();

        (await RegisterAsync(s, """{"redirect_uris":["https://a.test/cb"]}""", "application/x-www-form-urlencoded")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await RegisterAsync(s, "{\"redirect_uris\":[\"https://a.test/cb\"],\"p\":\"" + new string('a', 20 * 1024) + "\"}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Registration_IsLimitedPerAddress_To20AnHour()
    {
        await using var s = await NewSetupAsync();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 21; i++)
        {
            statuses.Add((await RegisterAsync(s, """{"redirect_uris":["https://a.test/cb"]}""")).StatusCode);
        }

        statuses.Take(20).ShouldAllBe(status => status == HttpStatusCode.Created);
        statuses[20].ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Registration_Is404WhenTheKillSwitchIsOff()
    {
        await using var s = await NewSetupAsync();
        s.Host.Factory.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<McpOptions>>().Value.Enabled = false;

        (await RegisterAsync(s, """{"redirect_uris":["https://a.test/cb"]}""")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AClientThatAskedForReadOnly_CannotGetWrite()
    {
        await using var s = await NewSetupAsync();
        var body = await (await RegisterAsync(s, """{"client_name":"ro","redirect_uris":["https://ro.test/cb"],"scope":"finance.read"}""")).Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var clientId = body.GetProperty("client_id").GetString()!;
        await s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId, scopes: "finance.read finance.write", clientId: clientId, redirectUri: "https://ro.test/cb");

        var response = await s.Browser.GetAsync(s.Client.AuthorizeUrl("finance.read finance.write", clientId, "https://ro.test/cb"));

        response.Headers.Location?.ToString().ShouldNotContain("code=");
    }

    // ---- Daily prune ----

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ThePrune_RemovesOldDynamicClientsThatNeverConnected_AndNothingElse()
    {
        await using var s = await NewSetupAsync();
        var unused = (await (await RegisterAsync(s, """{"client_name":"unused","redirect_uris":["https://unused.test/cb"]}""")).Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("client_id").GetString()!;
        var used = (await (await RegisterAsync(s, """{"client_name":"used","redirect_uris":["https://used.test/cb"]}""")).Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("client_id").GetString()!;
        await OAuthTestClient.RegisterClientAsync(s.Host);
        await s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId, clientId: used, redirectUri: "https://used.test/cb");
        (await s.Browser.GetAsync(s.Client.AuthorizeUrl(clientId: used, redirectUri: "https://used.test/cb"))).Headers.Location!.ToString().ShouldContain("code=");

        using var scope = s.Host.Factory.Services.CreateScope();
        var prune = scope.ServiceProvider.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<McpClientPruneService>().Single();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        (await prune.PruneAsync(DateTimeOffset.UtcNow.AddDays(1), TestContext.Current.CancellationToken)).ShouldBe(0, "too young");
        (await prune.PruneAsync(DateTimeOffset.UtcNow.AddDays(31), TestContext.Current.CancellationToken)).ShouldBe(1);

        (await applications.FindByClientIdAsync(unused, TestContext.Current.CancellationToken)).ShouldBeNull();
        (await applications.FindByClientIdAsync(used, TestContext.Current.CancellationToken)).ShouldNotBeNull("it has a connection");
        (await applications.FindByClientIdAsync(OAuthTestClient.ClientId, TestContext.Current.CancellationToken)).ShouldNotBeNull("not dynamic");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheMetadata_AdvertisesRegistrationAndMetadataDocuments()
    {
        await using var s = await NewSetupAsync();

        var metadata = await TestBrowser.ReadJsonAsync(await s.Host.NewBrowser().GetAsync("/.well-known/oauth-authorization-server"));

        metadata.GetProperty("client_id_metadata_document_supported").GetBoolean().ShouldBeTrue();
        metadata.GetProperty("registration_endpoint").GetString().ShouldBe(AuthTestHost.Origin + "/oauth/register");
    }
}
