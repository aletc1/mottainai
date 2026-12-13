using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Mottainai.Web.Infrastructure.OAuth;
using Mottainai.Web.Mcp;

namespace Mottainai.UnitTests.Mcp;

/// <summary>Each access class needs its own scope: finance access never opens an investment tool and market access never opens a finance one.</summary>
public class McpCallerTests
{
    private static McpCaller Caller(params string[] scopes)
    {
        var identity = new ClaimsIdentity(
            [new Claim(McpClaims.AuthorizationId, "authz-1"), new Claim(McpClaims.ClientId, "https://claude.ai/oauth/mcp-oauth-client-metadata"), .. scopes.Select(s => new Claim(McpClaims.Scope, s))],
            McpClaims.AuthenticationType);

        return new McpCaller(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } });
    }

    [Fact]
    public void AFinanceOnlyConnection_ReadsAndWritesFinance_AndSeesNothingOfTheMarket()
    {
        var caller = Caller("finance.read", "finance.write", "offline_access");

        caller.Allows(McpAccess.Read).ShouldBeTrue();
        caller.Allows(McpAccess.Write).ShouldBeTrue();
        caller.Allows(McpAccess.MarketRead).ShouldBeFalse();
        caller.Allows(McpAccess.InvestmentWrite).ShouldBeFalse();
    }

    [Fact]
    public void MarketRead_OpensTheReadToolsOnly()
    {
        var caller = Caller("finance.read", "market.read");

        caller.Allows(McpAccess.MarketRead).ShouldBeTrue();
        caller.Allows(McpAccess.InvestmentWrite).ShouldBeFalse();
        caller.Allows(McpAccess.Write).ShouldBeFalse();
    }

    [Fact]
    public void InvestmentWrite_NeedsMarketReadToo_EvenForATokenThatSomehowCarriesOnlyIt()
    {
        Caller("finance.read", "market.read", "investment.write").Allows(McpAccess.InvestmentWrite).ShouldBeTrue();
        Caller("finance.read", "investment.write").Allows(McpAccess.InvestmentWrite).ShouldBeFalse();
    }

    [Fact]
    public void TheMarketScopes_DoNotOpenFinanceWrites()
    {
        Caller("finance.read", "market.read", "investment.write").Allows(McpAccess.Write).ShouldBeFalse();
    }

    [Fact]
    public void TheClientLabel_IsTheHostOfAMetadataDocumentId_OrTheRegisteredId()
    {
        Caller("finance.read").ClientLabel.ShouldBe("claude.ai");
    }

    [Theory]
    [InlineData(McpAccess.Read, false)]
    [InlineData(McpAccess.MarketRead, false)]
    [InlineData(McpAccess.Write, true)]
    [InlineData(McpAccess.InvestmentWrite, true)]
    public void OnlyWritesSpendTheWriteQuota(McpAccess access, bool write) => McpAccessRules.IsWrite(access).ShouldBe(write);
}
