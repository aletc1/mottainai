using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.UnitTests.OAuth;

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
