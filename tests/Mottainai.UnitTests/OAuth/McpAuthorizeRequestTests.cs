using Mottainai.Web.Application.OAuth;

namespace Mottainai.UnitTests.OAuth;

public class McpAuthorizeRequestTests
{
    private const string Challenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";

    private static string Url(string extra = "") =>
        $"/oauth/authorize?client_id=https%3A%2F%2Fclaude.ai%2Foauth%2Fmeta&redirect_uri=https%3A%2F%2Fclaude.ai%2Fcb&response_type=code&scope=finance.read%20finance.write&state=s1&code_challenge={Challenge}&code_challenge_method=S256{extra}";

    [Fact]
    public void AWellFormedRequest_IsReadBackExactly()
    {
        McpAuthorizeRequest.TryParse(Url(), out var request).ShouldBeTrue();

        request.ClientId.ShouldBe("https://claude.ai/oauth/meta");
        request.RedirectUri.ShouldBe("https://claude.ai/cb");
        request.CodeChallenge.ShouldBe(Challenge);
        request.State.ShouldBe("s1");
        request.Scopes.ShouldBe(["finance.read", "finance.write"]);
        request.LocalUrl.ShouldBe(Url());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://evil.test/oauth/authorize?client_id=a")]
    [InlineData("//evil.test/oauth/authorize?client_id=a")]
    [InlineData("/oauth/authorize")]
    [InlineData("/oauth/authorizeX?client_id=a")]
    [InlineData("/oauth/token?client_id=a")]
    [InlineData("/api/members?x=/oauth/authorize?")]
    public void ADifferentPlace_IsRefused(string? value) => McpAuthorizeRequest.TryParse(value, out _).ShouldBeFalse();

    [Theory]
    [InlineData("&client_id=second")]
    [InlineData("&redirect_uri=https%3A%2F%2Fevil.test%2Fcb")]
    [InlineData("&code_challenge=other")]
    [InlineData("&response_type=token")]
    [InlineData("&state=again")]
    [InlineData("&scope=finance.write")]
    public void ARepeatedParameter_IsRefused_BecauseTwoReadersWouldDisagree(string extra) => McpAuthorizeRequest.TryParse(Url(extra), out _).ShouldBeFalse();

    [Fact]
    public void WeakOrMissingPkce_IsRefused()
    {
        McpAuthorizeRequest.TryParse(Url().Replace("S256", "plain"), out _).ShouldBeFalse();
        McpAuthorizeRequest.TryParse(Url().Replace("&code_challenge_method=S256", ""), out _).ShouldBeFalse();
        McpAuthorizeRequest.TryParse(Url().Replace(Challenge, "short"), out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("\r\nX-Injected: 1")]
    [InlineData("\\evil")]
    [InlineData("\u0000")]
    public void ControlCharactersAndBackslashes_AreRefused(string extra) => McpAuthorizeRequest.TryParse(Url(extra), out _).ShouldBeFalse();

    [Fact]
    public void AnOverlongRequest_IsRefused() => McpAuthorizeRequest.TryParse(Url("&x=" + new string('a', 5000)), out _).ShouldBeFalse();

    [Fact]
    public void NoScope_MeansNoScopes_AndTheHandlerOffersReadOnly()
    {
        McpAuthorizeRequest.TryParse(Url().Replace("&scope=finance.read%20finance.write", ""), out var request).ShouldBeTrue();

        request.Scopes.ShouldBeEmpty();
    }
}
