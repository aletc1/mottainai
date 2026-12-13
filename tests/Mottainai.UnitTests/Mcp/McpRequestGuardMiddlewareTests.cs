using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.OAuth;
using Mottainai.Web.Infrastructure.Authentication;
using Mottainai.Web.Infrastructure.OAuth;
using Mottainai.Web.Mcp;
using NSubstitute;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.UnitTests.Mcp;

/// <summary>The guard of <c>/mcp</c> with the token validation stubbed: what each way of presenting a token that is not for this resource ends in.</summary>
public class McpRequestGuardMiddlewareTests
{
    private static readonly McpUrls Urls = new(Options.Create(new AuthOptions { PublicOrigin = "https://mottainai.test" }));
    private static readonly Guid User = Guid.NewGuid();
    private static readonly Guid Tenant = Guid.NewGuid();

    private static ClaimsPrincipal Token(string[]? audiences = null, string scope = "finance.read finance.write", Guid? tenant = null, string? authorization = "authz-1")
    {
        var identity = new ClaimsIdentity("test");
        identity.AddClaim(new Claim(Claims.Subject, User.ToString("D")));

        foreach (var audience in audiences ?? ["https://mottainai.test/mcp"])
        {
            identity.AddClaim(new Claim(Claims.Audience, audience));
        }

        identity.AddClaim(new Claim(Claims.Scope, scope));
        identity.AddClaim(new Claim(AuthClaims.TenantId, (tenant ?? Tenant).ToString("D")));

        if (authorization is not null)
        {
            identity.AddClaim(new Claim(Claims.Private.AuthorizationId, authorization));
        }

        identity.AddClaim(new Claim(Claims.ClientId, "client-x"));
        return new ClaimsPrincipal(identity);
    }

    private static async Task<(HttpContext Context, bool Passed)> RunAsync(AuthenticateResult result, bool enabled = true, bool grantActive = true)
    {
        var authentication = Substitute.For<IAuthenticationService>();
        authentication.AuthenticateAsync(Arg.Any<HttpContext>(), OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme).Returns(result);
        var grants = Substitute.For<IMcpGrantStatus>();
        grants.IsActiveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(grantActive);

        var services = new ServiceCollection().AddSingleton(authentication).BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = "/mcp";
        context.Response.Body = new MemoryStream();

        var passed = false;
        var middleware = new McpRequestGuardMiddleware(_ =>
        {
            passed = true;
            return Task.CompletedTask;
        });
        using var limits = new McpRateLimits(Options.Create(new McpOptions()));
        await middleware.InvokeAsync(context, Options.Create(new McpOptions { Enabled = enabled }), Urls, grants, limits);
        return (context, passed);
    }

    private static AuthenticateResult Ok(ClaimsPrincipal principal) => AuthenticateResult.Success(new AuthenticationTicket(principal, "test"));

    [Fact]
    public async Task AValidToken_Passes_AndTheUserBecomesThePrincipalTheTokenProved()
    {
        var (context, passed) = await RunAsync(Ok(Token()));

        passed.ShouldBeTrue();
        context.User.FindFirstValue(ClaimTypes.NameIdentifier).ShouldBe(User.ToString("D"));
        context.User.FindFirstValue(AuthClaims.TenantId).ShouldBe(Tenant.ToString("D"));
        McpClaims.ScopesOf(context.User).ShouldBe(["finance.read", "finance.write"]);
        McpClaims.IsMcpPrincipal(context.User).ShouldBeTrue();
    }

    [Fact]
    public async Task NoToken_Is401WithTheMetadataPointer_AndNoErrorAttribute()
    {
        var (context, passed) = await RunAsync(AuthenticateResult.NoResult());

        passed.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(401);
        var challenge = context.Response.Headers.WWWAuthenticate.ToString();
        challenge.ShouldBe("Bearer resource_metadata=\"https://mottainai.test/.well-known/oauth-protected-resource/mcp\", scope=\"finance.read finance.write market.read investment.write\"");
    }

    [Fact]
    public async Task ABadToken_Is401InvalidToken()
    {
        var (context, passed) = await RunAsync(AuthenticateResult.Fail("expired"));

        passed.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(401);
        context.Response.Headers.WWWAuthenticate.ToString().ShouldContain("error=\"invalid_token\"");
    }

    [Theory]
    [InlineData("https://mottainai.test/api")]
    [InlineData("https://mottainai.test")]
    [InlineData("https://other.test/mcp")]
    [InlineData("https://mottainai.test/mcp/extra")]
    public async Task ATokenIssuedForAnotherAudience_IsRefused(string audience)
    {
        var (context, passed) = await RunAsync(Ok(Token(audiences: [audience])));

        passed.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(401);
    }

    [Fact]
    public async Task ATokenWithNoAudience_IsRefused_NotTreatedAsAudienceless()
    {
        var (_, passed) = await RunAsync(Ok(Token(audiences: [])));

        passed.ShouldBeFalse();
    }

    [Fact]
    public async Task ATrailingSlashOnTheAudience_StillMatches()
    {
        var (_, passed) = await RunAsync(Ok(Token(audiences: ["https://mottainai.test/mcp/"])));

        passed.ShouldBeTrue();
    }

    [Theory]
    [InlineData("offline_access")]
    [InlineData("openid email")]
    [InlineData("")]
    public async Task ATokenWithoutAFinanceScope_Is403InsufficientScope(string scope)
    {
        var (context, passed) = await RunAsync(Ok(Token(scope: scope)));

        passed.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(403);
        context.Response.Headers.WWWAuthenticate.ToString().ShouldContain("error=\"insufficient_scope\"");
    }

    [Fact]
    public async Task ATokenBoundToNoTenant_IsRefused_NeverGivenOne()
    {
        var principal = Token();
        ((ClaimsIdentity)principal.Identity!).RemoveClaim(principal.FindFirst(AuthClaims.TenantId));

        var (context, passed) = await RunAsync(Ok(principal));

        passed.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(401);
    }

    [Fact]
    public async Task ATokenWithoutAnAuthorizationId_FailsClosed()
    {
        var (context, passed) = await RunAsync(Ok(Token(authorization: null)));

        passed.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(401);
    }

    [Fact]
    public async Task ARevokedConnection_Is401_EvenWithAnUnexpiredToken()
    {
        var (context, passed) = await RunAsync(Ok(Token()), grantActive: false);

        passed.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(401);
        context.Response.Headers.WWWAuthenticate.ToString().ShouldContain("revoked");
    }

    [Fact]
    public async Task WithTheKillSwitchOff_ItIsAPlain404_WithNoChallenge()
    {
        var (context, passed) = await RunAsync(Ok(Token()), enabled: false);

        passed.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(404);
        context.Response.Headers.ContainsKey("WWW-Authenticate").ShouldBeFalse();
    }

    [Fact]
    public async Task TheChallenge_NeverEchoesTheTokenOrAnyHeader()
    {
        var (context, _) = await RunAsync(AuthenticateResult.Fail("Bearer eyJsecret.value.here"));

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync(TestContext.Current.CancellationToken);
        (body + context.Response.Headers.WWWAuthenticate).ShouldNotContain("eyJ");
        (body + context.Response.Headers.WWWAuthenticate).ShouldNotContain("secret");
    }
}
