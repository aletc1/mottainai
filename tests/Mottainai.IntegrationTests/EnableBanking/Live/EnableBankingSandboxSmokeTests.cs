using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Infrastructure;
using Mottainai.Web.Infrastructure.EnableBanking;

namespace Mottainai.IntegrationTests.EnableBanking.Live;

/// <summary>
/// Against the real Enable Banking sandbox. Skipped unless <c>MOTTAINAI_EB_SANDBOX_APP_ID</c> and <c>MOTTAINAI_EB_SANDBOX_KEY_PATH</c> (a PEM file) are set, so
/// it never runs on a machine or in a pipeline without a sandbox application:
/// <c>MOTTAINAI_EB_SANDBOX_APP_ID=... MOTTAINAI_EB_SANDBOX_KEY_PATH=~/.secrets/enablebanking/sandbox.pem dotnet test --filter SandboxSmoke</c>.
/// It lists the banks, creates an authorisation URL for the Mock ASPSP (it does not follow it) and reads <c>GET /application</c>. It also prints the names of the
/// response headers, which is how the request-id header, undocumented, can be confirmed.
/// </summary>
public class EnableBankingSandboxSmokeTests
{
    [Fact]
    public async Task SandboxSmoke_ListsBanks_StartsAnAuthorisation_AndValidatesTheConnector()
    {
        var appId = Environment.GetEnvironmentVariable("MOTTAINAI_EB_SANDBOX_APP_ID");
        var keyPath = Environment.GetEnvironmentVariable("MOTTAINAI_EB_SANDBOX_KEY_PATH");
        Assert.SkipUnless(!string.IsNullOrWhiteSpace(appId) && !string.IsNullOrWhiteSpace(keyPath), "Set MOTTAINAI_EB_SANDBOX_APP_ID and MOTTAINAI_EB_SANDBOX_KEY_PATH to run it.");

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EnableBanking:Apps:0:Name"] = "sandbox",
            ["EnableBanking:Apps:0:AppId"] = appId,
            ["EnableBanking:Apps:0:PrivateKeyPath"] = keyPath,
            ["Iban:HmacKey"] = Convert.ToBase64String("smoke-test-key-smoke-test-key-32b!"u8.ToArray()),
        });
        builder.AddServiceDefaults();
        builder.AddIbanHashing();
        builder.AddEnableBanking();
        using var host = builder.Build();
        var provider = host.Services.GetRequiredService<IBankDataProvider>();
        var connector = new BankConnector(appId!, "sandbox");
        var ct = TestContext.Current.CancellationToken;

        var banks = await provider.ListAspspsAsync(connector, "ES", ct);
        var mock = banks.FirstOrDefault(b => b.Ref.Name == "Mock ASPSP");
        mock.ShouldNotBeNull("the sandbox lists the Mock ASPSP for ES");

        var validity = (mock.MaximumConsentValidity ?? TimeSpan.FromDays(90)) - TimeSpan.FromMinutes(5);
        var application = await provider.ValidateConnectorAsync(connector, ct);
        application.Active.ShouldBeTrue();
        application.RedirectUrls.ShouldNotBeEmpty();

        var started = await provider.StartAuthorisationAsync(
            new BankCall(connector),
            new AuthorisationRequest(mock.Ref, DateTimeOffset.UtcNow + validity, Guid.NewGuid().ToString("N"), application.RedirectUrls[0], "personal"),
            ct);
        started.Url.ShouldStartWith("https://");
        started.AuthorizationId.ShouldNotBeNullOrEmpty();

        // The response header names of one call, to confirm which one carries the request id (the reference does not say).
        var jwt = await host.Services.GetRequiredService<EnableBankingJwtProvider>().GetTokenAsync(connector, ct);
        using var http = host.Services.GetRequiredService<IHttpClientFactory>().CreateClient(typeof(EnableBankingClient).FullName!);
        using var request = new HttpRequestMessage(HttpMethod.Get, "application");
        request.Headers.Authorization = new("Bearer", jwt);
        using var response = await http.SendAsync(request, ct);
        TestContext.Current.SendDiagnosticMessage($"GET /application {(int)response.StatusCode}; response headers: {string.Join(", ", response.Headers.Select(h => h.Key))}");
    }
}
