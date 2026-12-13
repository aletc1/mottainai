using Microsoft.Extensions.Hosting;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Hosting;

/// <summary>
/// HSTS behind the Container Apps ingress. No container needed: the database is unreachable on purpose and the
/// header is added before the controller runs, whatever the status code.
/// </summary>
public class TransportSecurityTests
{
    private const string PublicHost = "finanzas.example.test";
    private const string HstsHeader = "Strict-Transport-Security";

    [Fact]
    public async Task Production_BehindIngressOverHttps_SendsHsts()
    {
        var response = await GetHealthAsync(Environments.Production, host: PublicHost, forwardedProto: "https");

        response.Headers.TryGetValues(HstsHeader, out var values).ShouldBeTrue();
        values!.Single().ShouldBe("max-age=63072000; includeSubDomains");
    }

    [Fact]
    public async Task Production_WhenTheOriginalRequestWasHttp_DoesNotSendHsts()
    {
        // HSTS must only ever be sent over HTTPS (RFC 6797 section 7.2).
        var response = await GetHealthAsync(Environments.Production, host: PublicHost, forwardedProto: "http");

        response.Headers.Contains(HstsHeader).ShouldBeFalse();
    }

    [Fact]
    public async Task Production_WithoutForwardedProto_DoesNotSendHsts()
    {
        var response = await GetHealthAsync(Environments.Production, host: PublicHost, forwardedProto: null);

        response.Headers.Contains(HstsHeader).ShouldBeFalse();
    }

    [Fact]
    public async Task Development_NeverSendsHsts()
    {
        // A browser that learned HSTS for localhost would break the local HTTP endpoints for a year.
        var response = await GetHealthAsync(Environments.Development, host: PublicHost, forwardedProto: "https");

        response.Headers.Contains(HstsHeader).ShouldBeFalse();
    }

    private static async Task<HttpResponseMessage> GetHealthAsync(string environment, string host, string? forwardedProto)
    {
        await using var factory = new MottainaiWebApplicationFactory(environment, MottainaiWebApplicationFactory.UnreachableConnectionString);
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Host = host;
        if (forwardedProto is not null)
        {
            request.Headers.Add("X-Forwarded-Proto", forwardedProto);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
