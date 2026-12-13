using System.Net;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Hosting;

/// <summary>The S11 per-address limits of the API. The limiter runs before authentication, so an anonymous caller exhausts a window the same way a signed-in one does.</summary>
public class ApiRateLimitTests(PostgresFixture postgres)
{
    private static Dictionary<string, string?> Limit(string key, int value) => new() { [$"RateLimits:{key}"] = value.ToString(System.Globalization.CultureInfo.InvariantCulture) };

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("BankOperationsPerMinute", "/api/bank-connections/sync-me")]
    [InlineData("BankOperationsPerMinute", "/api/connectors")]
    [InlineData("BulkChangesPerMinute", "/api/change-sets/00000000-0000-0000-0000-000000000001/apply")]
    [InlineData("BulkChangesPerMinute", "/api/change-sets/00000000-0000-0000-0000-000000000001/undo")]
    [InlineData("BulkChangesPerMinute", "/api/rules/apply-all")]
    [InlineData("BulkChangesPerMinute", "/api/rules/apply-all/")]
    [InlineData("BulkChangesPerMinute", "/api/change-sets/reclassify")]
    [InlineData("BulkChangesPerMinute", "/api/categories/00000000-0000-0000-0000-000000000001/merge")]
    [InlineData("BulkChangesPerMinute", "/api/tags/00000000-0000-0000-0000-000000000001/merge")]
    [InlineData("BulkChangesPerMinute", "/api/change-sets/00000000-0000-0000-0000-000000000001/apply/")]
    [InlineData("BulkChangesPerMinute", "/API/Change-Sets/00000000-0000-0000-0000-000000000001/UNDO")]
    [InlineData("MarketLookupsPerMinute", "/api/market/instruments/lookup")]
    [InlineData("ConsentPerMinute", "/api/oauth/consent/approve")]
    [InlineData("ApiWritePerMinute", "/api/members")]
    public async Task AnUnsafeApiCall_IsLimitedPerAddress_WithTheWindowItsBucketHas(string setting, string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres, Limit(setting, 2));
        var browser = host.NewBrowser();

        (await browser.PostAsync(path, new { })).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        (await browser.PostAsync(path, new { })).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);

        var limited = await browser.PostAsync(path, new { });
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests, path);
        limited.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var retryAfter = int.Parse(limited.Headers.GetValues("Retry-After").Single(), System.Globalization.CultureInfo.InvariantCulture);
        retryAfter.ShouldBeInRange(1, 60);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OrdinaryWrites_AreNotInTheBulkBucket()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres, Limit("BulkChangesPerMinute", 1));
        var browser = host.NewBrowser();

        // Creating a rule, and classifying one movement by hand (a person triaging a list does that many times a minute), are not bulk changes.
        for (var i = 0; i < 5; i++)
        {
            (await browser.PostAsync("/api/rules", new { })).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
            (await browser.PostAsync("/api/change-sets/classify/00000000-0000-0000-0000-000000000001", new { })).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSessionCheck_HasItsOwnWindow_AndDoesNotSpendTheSignInBudget()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres, new Dictionary<string, string?> { ["Auth:AuthRequestsPerMinute"] = "2", ["RateLimits:SessionChecksPerMinute"] = "5" });
        var browser = host.NewBrowser();

        for (var i = 0; i < 5; i++)
        {
            (await browser.GetAsync(i % 2 == 0 ? "/auth/me" : "/auth/csrf")).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        (await browser.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        // The sign-in window is untouched by those: its own two requests still pass.
        (await browser.GetAsync("/auth/providers")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await browser.GetAsync("/auth/providers")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await browser.GetAsync("/auth/providers")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheHourlyRegistrationWindow_SaysSoInRetryAfter()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var browser = host.NewBrowser();

        HttpResponseMessage last = null!;
        for (var i = 0; i < 21; i++)
        {
            last = await browser.PostAsync("/oauth/register", new { });
        }

        last.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        int.Parse(last.Headers.GetValues("Retry-After").Single(), System.Globalization.CultureInfo.InvariantCulture).ShouldBeGreaterThan(60);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AForgedClientAddress_DoesNotChangeTheBucket_WhenTheFrontDoorIdIsSet()
    {
        const string frontDoor = "00000000-aaaa-bbbb-cccc-000000000001";
        await using var host = await AuthTestHost.CreateAsync(postgres, new Dictionary<string, string?> { ["Hosting:FrontDoorId"] = frontDoor, ["Auth:AuthRequestsPerMinute"] = "2" });
        var browser = host.NewBrowser();

        for (var i = 0; i < 3; i++)
        {
            // Each request claims to be somebody else, but without our Front Door's id the claim is ignored: they all share the connection's own bucket.
            var request = new HttpRequestMessage(HttpMethod.Get, "/auth/providers");
            request.Headers.TryAddWithoutValidation("X-Azure-ClientIP", $"203.0.113.{i + 1}");
            var response = await browser.SendAsync(request);
            if (i < 2)
            {
                response.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
            }
            else
            {
                response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
            }
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheClientAddress_IsTrusted_OnlyFromOurFrontDoor()
    {
        const string frontDoor = "00000000-aaaa-bbbb-cccc-000000000001";
        await using var host = await AuthTestHost.CreateAsync(postgres, new Dictionary<string, string?> { ["Hosting:FrontDoorId"] = frontDoor, ["Auth:AuthRequestsPerMinute"] = "1" });
        var browser = host.NewBrowser();

        // Two different people through our Front Door: separate buckets, so neither is limited.
        foreach (var address in new[] { "203.0.113.10", "203.0.113.11" })
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/auth/providers");
            request.Headers.TryAddWithoutValidation("X-Azure-FDID", frontDoor);
            request.Headers.TryAddWithoutValidation("X-Azure-ClientIP", address);
            (await browser.SendAsync(request)).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }
    }
}
