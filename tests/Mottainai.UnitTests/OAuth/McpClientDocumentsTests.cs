using System.Text.Json;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.UnitTests.OAuth;

public class McpClientDocumentsTests
{
    // Modelled on the document Claude publishes (the facts that matter: an https client_id equal to the document's URL, the connector callback, public client, and the
    // jwt-bearer grant in the list, which Trustalia's postmortem shows must be ignored and never refused). It has no "scope", so every scope is registered.
    public const string ClaudeDocument = """
        {
          "client_id": "https://claude.ai/oauth/mcp-oauth-client-metadata",
          "client_name": "Claude",
          "client_uri": "https://claude.ai",
          "redirect_uris": ["https://claude.ai/api/mcp/auth_callback"],
          "grant_types": ["authorization_code", "refresh_token", "urn:ietf:params:oauth:grant-type:jwt-bearer"],
          "response_types": ["code"],
          "token_endpoint_auth_method": "none"
        }
        """;

    private static (bool Ok, McpClientDocument? Document, string Error) Parse(string json, bool requireName = true)
    {
        using var doc = JsonDocument.Parse(json);
        var ok = McpClientDocuments.TryParse(doc.RootElement.Clone(), requireName, out var document, out var error);
        return (ok, document, error);
    }

    [Fact]
    public void ClaudesDocument_IsAccepted_WithAllScopes_AndTheJwtBearerGrantIgnored()
    {
        var (ok, document, error) = Parse(ClaudeDocument);

        ok.ShouldBeTrue(error);
        document!.ClientId.ShouldBe("https://claude.ai/oauth/mcp-oauth-client-metadata");
        document.Name.ShouldBe("Claude");
        document.RedirectUris.Select(u => u.OriginalString).ShouldBe(["https://claude.ai/api/mcp/auth_callback"]);
        document.Scopes.ShouldBe(["finance.read", "finance.write", "offline_access"]);
        document.RefreshToken.ShouldBeTrue();
    }

    [Fact]
    public void AClientThatOnlyListsJwtBearerAndDeviceCode_IsRefused_NeverGrantedThem()
    {
        Parse("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"grant_types":["urn:ietf:params:oauth:grant-type:jwt-bearer","urn:ietf:params:oauth:grant-type:device_code"]}""").Ok.ShouldBeFalse();
    }

    [Fact]
    public void Refresh_IsOnlyGranted_WhenListed_AndOfflineAccessIsAmongTheScopes()
    {
        Parse("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"grant_types":["authorization_code"]}""").Document!.RefreshToken.ShouldBeFalse();
        Parse("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"scope":"finance.read"}""").Document!.RefreshToken.ShouldBeFalse();
        Parse("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"scope":"finance.read offline_access"}""").Document!.RefreshToken.ShouldBeTrue();
    }

    [Theory]
    [InlineData("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"client_secret":"s"}""", "client-secret-not-allowed")]
    [InlineData("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"client_secret_expires_at":0}""", "client-secret-not-allowed")]
    [InlineData("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"token_endpoint_auth_method":"client_secret_basic"}""", "only-public-clients")]
    [InlineData("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"token_endpoint_auth_method":"private_key_jwt"}""", "only-public-clients")]
    [InlineData("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"response_types":["code","token"]}""", "invalid-response-types")]
    [InlineData("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"response_types":["id_token"]}""", "invalid-response-types")]
    [InlineData("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"grant_types":["client_credentials"]}""", "invalid-grant-types")]
    [InlineData("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"grant_types":"authorization_code"}""", "invalid-grant-types")]
    [InlineData("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"scope":"openid profile"}""", "no-finance-scope")]
    [InlineData("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"scope":"offline_access"}""", "no-finance-scope")]
    [InlineData("""{"redirect_uris":["https://a.test/cb"]}""", "client-name-required")]
    [InlineData("""{"client_name":"   ","redirect_uris":["https://a.test/cb"]}""", "client-name-required")]
    [InlineData("""{"client_name":"x"}""", "invalid-redirect-uri")]
    [InlineData("""{"client_name":"x","redirect_uris":[]}""", "invalid-redirect-uri")]
    [InlineData("""{"client_name":"x","redirect_uris":"https://a.test/cb"}""", "invalid-redirect-uri")]
    [InlineData("""{"client_name":"x","redirect_uris":[1]}""", "invalid-redirect-uri")]
    [InlineData("""[]""", "document-not-an-object")]
    public void ADocumentOutsideTheProfile_IsRefused_WithAFixedReason(string json, string reason)
    {
        var (ok, document, error) = Parse(json);

        ok.ShouldBeFalse();
        document.ShouldBeNull();
        error.ShouldBe(reason);
    }

    [Fact]
    public void UnknownScopes_AreDropped_NotGranted()
    {
        var (_, document, _) = Parse("""{"client_name":"x","redirect_uris":["https://a.test/cb"],"scope":"openid finance.read admin"}""");

        document!.Scopes.ShouldBe(["finance.read"]);
    }

    [Fact]
    public void TooManyRedirectUris_AreRefused()
    {
        var uris = string.Join(',', Enumerable.Range(0, McpRedirectUris.MaxCount + 1).Select(i => $"\"https://a.test/{i}\""));

        Parse($$"""{"client_name":"x","redirect_uris":[{{uris}}]}""").Ok.ShouldBeFalse();
        Parse($$"""{"client_name":"x","redirect_uris":[{{string.Join(',', Enumerable.Range(0, McpRedirectUris.MaxCount).Select(i => $"\"https://a.test/{i}\""))}}]}""").Ok.ShouldBeTrue();
    }

    [Fact]
    public void ADynamicRegistration_NeedsNoName_ButGetsADefaultOne()
    {
        var (ok, document, _) = Parse("""{"redirect_uris":["http://localhost/callback"]}""", requireName: false);

        ok.ShouldBeTrue();
        document!.Name.ShouldBe("Unnamed application");
    }

    [Theory]
    [InlineData("Claude‮ gnirpS", "Claude gnirpS")]
    [InlineData("Line\nbreak\tTab", "Line break Tab")]
    [InlineData("Zero​width", "Zerowidth")]
    [InlineData("  many   spaces  ", "many spaces")]
    public void TheName_CannotDisguiseItself(string input, string expected) => McpClientDocuments.Sanitise(input).ShouldBe(expected);

    [Fact]
    public void TheName_IsCappedAt100Characters() => McpClientDocuments.Sanitise(new string('a', 500)).Length.ShouldBe(100);
}

public class McpRedirectUrisTests
{
    [Theory]
    [InlineData("https://claude.ai/api/mcp/auth_callback")]
    [InlineData("https://a.test:8443/cb?x=1")]
    [InlineData("http://localhost/callback")]
    [InlineData("http://localhost:3118/callback")]
    [InlineData("http://127.0.0.1:49152/callback")]
    [InlineData("http://[::1]:5000/callback")]
    public void Accepted(string uri) => McpRedirectUris.TryNormalise(uri, out _).ShouldBeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("/relative")]
    [InlineData("http://a.test/cb")]
    [InlineData("http://localhost.evil.test/cb")]
    [InlineData("ftp://a.test/cb")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,x")]
    [InlineData("file:///etc/passwd")]
    [InlineData("vscode://publisher.ext/callback")]
    [InlineData("cursor://anysphere.cursor/callback")]
    [InlineData("com.example.app:/oauth")]
    [InlineData("https://a.test/cb#fragment")]
    [InlineData("https://user:pass@a.test/cb")]
    [InlineData("https://a.test/cb\n")]
    public void Refused(string uri) => McpRedirectUris.TryNormalise(uri, out _).ShouldBeFalse();

    [Fact]
    public void AnOverlongUri_IsRefused() => McpRedirectUris.TryNormalise("https://a.test/" + new string('a', McpRedirectUris.MaxLength), out _).ShouldBeFalse();

    [Theory]
    [InlineData("http://localhost/callback", "http://localhost:3118/callback", true)]
    [InlineData("http://127.0.0.1/callback", "http://127.0.0.1:49152/callback", true)]
    [InlineData("http://localhost/callback", "http://localhost/callback", true)]
    [InlineData("http://localhost/callback", "http://127.0.0.1:3118/callback", false)]
    [InlineData("http://localhost/callback", "http://localhost:3118/other", false)]
    [InlineData("http://localhost/callback", "http://localhost:3118/callback?x=1", false)]
    [InlineData("http://localhost/callback", "https://localhost:3118/callback", false)]
    [InlineData("https://claude.ai/api/mcp/auth_callback", "https://claude.ai:444/api/mcp/auth_callback", false)]
    [InlineData("https://claude.ai/api/mcp/auth_callback", "https://claude.ai/api/mcp/auth_callback/", false)]
    [InlineData("https://claude.ai/api/mcp/auth_callback", "https://claude.ai/API/mcp/auth_callback", false)]
    public void Matching_IsExact_ExceptForTheLoopbackPort(string registered, string requested, bool expected) =>
        LoopbackRedirectUriHandler.Matches(registered, requested).ShouldBe(expected);
}
