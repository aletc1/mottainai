using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Mcp;

[Collection(PostgresCollectionDefinition.Name)]
public class McpServerSmokeTests(PostgresFixture postgres)
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheOfficialClient_ConnectsListsToolsAndCallsOne()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, family.OwnerUserId, family.TenantId);
        await OAuthTestClient.RegisterClientAsync(host);
        var tokens = await new OAuthTestClient(host).ConnectAsync(browser, family.OwnerUserId, family.TenantId);

        await using var client = await McpTestClient.ConnectAsync(host, tokens.AccessToken);
        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);
        var result = await client.CallToolAsync("list_accounts", cancellationToken: TestContext.Current.CancellationToken);

        tools.Select(t => t.Name).ShouldContain("search_transactions");
        client.ServerInstructions.ShouldNotBeNull();
        result.IsError.ShouldNotBe(true);
    }
}
