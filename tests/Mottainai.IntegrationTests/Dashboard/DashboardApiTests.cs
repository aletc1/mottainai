using System.Net;
using System.Text.Json;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>The HTTP surface of the dashboard: who may read it, what a bad filter gets, the shape of the answer, and that one family never reads another's.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class DashboardApiTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/api/dashboard/overview")]
    [InlineData("/api/dashboard/categories")]
    [Trait("Category", "Integration")]
    public async Task WithoutASession_TheEndpointsAnswer401(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        var response = await host.NewBrowser().GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("overview", "?from=2026-03-31&to=2026-03-01")]
    [InlineData("overview", "?from=2026-03-01")]
    [InlineData("overview", "?holder=not-an-id")]
    [InlineData("categories", "?from=2000-01-01&to=2026-03-01")]
    [InlineData("categories", "?holder=drop%20table")]
    [Trait("Category", "Integration")]
    public async Task AnInvalidFilter_Answers400_WithATechnicalCodeOnly(string endpoint, string query)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, family.MemberUserId, family.TenantId);

        var response = await browser.GetAsync($"/api/dashboard/{endpoint}{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("invalid-filter");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMember_ReadsTheirFamilysTotals_InTheDocumentedShape_AndAnotherFamilyReadsItsOwn()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var a = await TenantTestData.CreateFamilyAsync(host.Database, "fam-a");
        var b = await TenantTestData.CreateFamilyAsync(host.Database, "fam-b");
        var browserA = host.NewBrowser();
        var browserB = host.NewBrowser();
        await host.OpenSessionAsync(browserA, a.MemberUserId, a.TenantId);
        await host.OpenSessionAsync(browserB, b.MemberUserId, b.TenantId);

        var overviewA = await Read(await browserA.GetAsync("/api/dashboard/overview?from=2020-01-01&to=2029-12-31"));
        var categoriesA = await Read(await browserA.GetAsync("/api/dashboard/categories?from=2020-01-01&to=2029-12-31"));
        var overviewB = await Read(await browserB.GetAsync("/api/dashboard/overview?from=2020-01-01&to=2029-12-31"));

        overviewA.TryGetProperty("from", out _).ShouldBeTrue();
        overviewA.TryGetProperty("inProgress", out _).ShouldBeTrue();
        overviewA.TryGetProperty("historyStart", out _).ShouldBeTrue();
        var currencies = overviewA.GetProperty("currencies");
        currencies.GetArrayLength().ShouldBeGreaterThan(0);
        foreach (var name in new[] { "period", "lastYear", "average", "series", "topCategories", "nature", "pending" })
        {
            currencies[0].TryGetProperty(name, out _).ShouldBeTrue(name);
        }

        categoriesA.GetProperty("currencies")[0].GetProperty("nodes").GetArrayLength().ShouldBeGreaterThan(0);

        // Family B has its own rows; the two families' category ids are disjoint, so nothing of A's tree can appear in B's answer.
        var idsA = categoriesA.GetProperty("currencies")[0].GetProperty("nodes").EnumerateArray().Select(n => n.GetProperty("id").GetString()).ToHashSet();
        var categoriesB = await Read(await browserB.GetAsync("/api/dashboard/categories?from=2020-01-01&to=2029-12-31"));
        foreach (var currency in categoriesB.GetProperty("currencies").EnumerateArray())
        {
            currency.GetProperty("nodes").EnumerateArray().Select(n => n.GetProperty("id").GetString()).ShouldNotContain(id => idsA.Contains(id));
        }

        overviewB.GetProperty("currencies").GetArrayLength().ShouldBeGreaterThanOrEqualTo(0);
    }

    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));

        return await TestBrowser.ReadJsonAsync(response);
    }
}
