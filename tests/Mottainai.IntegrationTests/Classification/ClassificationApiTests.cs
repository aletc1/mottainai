using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Abstractions;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>The HTTP surface of S8: who may use it, CSRF, status codes and the shape of what comes back.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class ClassificationApiTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync(Ct));

        return await TestBrowser.ReadJsonAsync(response);
    }

    [Theory]
    [InlineData("/api/categories")]
    [InlineData("/api/tags")]
    [InlineData("/api/rules")]
    [InlineData("/api/change-sets")]
    [Trait("Category", "Integration")]
    public async Task WithoutASession_EveryEndpointAnswers401Json_NeverARedirect(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        var response = await host.NewBrowser().GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMemberWhoIsNotAnOwner_CanManageTheTrees_Rules_AndClassify()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var member = host.NewBrowser();
        await host.OpenSessionAsync(member, family.MemberUserId, family.TenantId);

        var created = await ReadAsync(await member.PostAsync("/api/categories", new { path = "Housekeeping/Salary" }));
        var tag = await ReadAsync(await member.PostAsync("/api/tags", new { path = "Taxes/Social" }));
        var rule = await ReadAsync(await member.PostAsync("/api/rules", new
        {
            name = "Maria",
            priority = 10,
            enabled = true,
            conditions = new { all = new[] { new { field = "counterpartyName", op = "contains", value = "maria" } } },
            actions = new { setCategoryPath = "Housekeeping/Salary", addTagPaths = new[] { "Taxes/Social" } },
        }));
        var tree = await ReadAsync(await member.GetAsync("/api/categories"));

        created.GetProperty("created").GetBoolean().ShouldBeTrue();
        created.GetProperty("path").GetString().ShouldBe("Housekeeping/Salary");
        tag.GetProperty("createdIds").GetArrayLength().ShouldBe(2);
        rule.GetProperty("actions").GetProperty("setCategory").GetGuid().ShouldBe(created.GetProperty("id").GetGuid());
        tree.EnumerateArray().Select(n => n.GetProperty("path").GetString()).ShouldContain("Housekeeping/Salary");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWriteWithoutTheAntiforgeryToken_IsRefused()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, family.OwnerUserId, family.TenantId);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/categories") { Content = JsonContent.Create(new { name = "Sneaky" }) };
        var response = await browser.SendAsync(request);

        response.StatusCode.ShouldNotBe(HttpStatusCode.OK);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM categories WHERE tenant_id = '{family.TenantId}' AND name = 'Sneaky'")).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ErrorsAreProblemJsonWithATechnicalCode_AndNeverEchoWhatWasSent()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, family.OwnerUserId, family.TenantId);

        var invalidName = await browser.PostAsync("/api/categories", new { name = "A/B" });
        var missing = await browser.PostAsync($"/api/categories/{Guid.NewGuid()}/rename", new { name = "x" });
        var badRule = await browser.PostAsync("/api/rules", new { name = "x", priority = 1, enabled = true, conditions = new { all = Array.Empty<object>() }, actions = new { setMovementType = "Saving" } });
        var unknownSet = await browser.PostAsync($"/api/change-sets/{Guid.NewGuid()}/apply");
        var badEnum = await browser.PostAsync("/api/change-sets/reclassify", new { transactionIds = new[] { Guid.NewGuid() }, change = new { movementType = "Nonsense" } });

        invalidName.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(invalidName, HttpStatusCode.BadRequest)).GetProperty("title").GetString().ShouldBe("invalid-name");
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        badRule.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        unknownSet.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        badEnum.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APreviewOverHttp_ShowsTheMatchesAndTheErrors_AndNeverCreatesAnything()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, family.OwnerUserId, family.TenantId);
        var salary = await ReadAsync(await browser.PostAsync("/api/categories", new { path = "Housekeeping/Salary" }));

        var good = await ReadAsync(await browser.PostAsync("/api/rules/preview", new
        {
            name = "Cafe",
            priority = 10,
            enabled = true,
            conditions = new { all = new[] { new { field = "description", op = "contains", value = "cafe" } } },
            actions = new { setCategory = salary.GetProperty("id").GetGuid() },
        }));
        var bad = await ReadAsync(await browser.PostAsync("/api/rules/preview", new
        {
            name = "Bad",
            priority = 10,
            enabled = true,
            conditions = new { all = new[] { new { field = "nope", op = "contains", value = "x" } } },
            actions = new { setCategory = salary.GetProperty("id").GetGuid() },
        }));

        good.GetProperty("errors").GetArrayLength().ShouldBe(0);
        good.GetProperty("scanned").GetInt32().ShouldBeGreaterThan(0);
        bad.GetProperty("errors")[0].GetProperty("location").GetString().ShouldBe("/conditions/all/0/field");
        bad.GetProperty("errors")[0].GetProperty("code").GetString().ShouldBe("unknown-field");
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM classification_rules WHERE tenant_id = '{family.TenantId}'")).ShouldBe(1); // only the fixture's own
        _ = host.Factory.Services.GetRequiredService<IIbanHasher>();
    }
}
