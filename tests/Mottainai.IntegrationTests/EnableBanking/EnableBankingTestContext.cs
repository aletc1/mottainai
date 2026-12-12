using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Infrastructure;
using Mottainai.Web.Infrastructure.EnableBanking;

namespace Mottainai.IntegrationTests.EnableBanking;

/// <summary>
/// The real pipeline (ServiceDefaults, <c>AddEnableBanking</c>, the signer, the resilience handler, the mappers) pointed at a fake Enable Banking, signing with a
/// throwaway PEM key like development does. The fake API has that key on record unless a test registers another one to simulate a wrong signature.
/// </summary>
internal sealed class EnableBankingTestContext : IAsyncDisposable
{
    public const string AppId = "app-id-1";

    public static readonly BankConnector Connector = new(AppId, "test");

    public static readonly BankCall Call = new(Connector, new AspspRef("Mock ASPSP", "ES"));

    private readonly RSA _signingKey = RSA.Create(2048);
    private readonly string _pemPath = Path.Combine(Path.GetTempPath(), $"mottainai-eb-{Guid.NewGuid():N}.pem");
    private readonly IHost _host;

    private EnableBankingTestContext(RSA? registeredKey, string registeredAppId, Action<FakeEnableBankingServer>? configure)
    {
        File.WriteAllText(_pemPath, _signingKey.ExportPkcs8PrivateKeyPem());
        Server = new FakeEnableBankingServer(registeredAppId, registeredKey ?? _signingKey);
        configure?.Invoke(Server);

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EnableBanking:BaseUrl"] = Server.Url + "/",
            ["EnableBanking:RetryDelay"] = "00:00:00.010",
            ["EnableBanking:Apps:0:Name"] = "test",
            ["EnableBanking:Apps:0:AppId"] = AppId,
            ["EnableBanking:Apps:0:PrivateKeyPath"] = _pemPath,
            ["Iban:HmacKey"] = Convert.ToBase64String(Encoding.UTF8.GetBytes("test-key-test-key-test-key-test-key!")),
        });
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Trace);
        builder.Logging.AddProvider(Logs);
        builder.AddServiceDefaults();
        builder.AddIbanHashing();
        builder.AddEnableBanking();
        _host = builder.Build();
    }

    public FakeEnableBankingServer Server { get; }

    public CapturingLoggerProvider Logs { get; } = new();

    public IServiceProvider Services => _host.Services;

    public IBankDataProvider Provider => _host.Services.GetRequiredService<IBankDataProvider>();

    public static async Task<EnableBankingTestContext> StartAsync(
        Action<FakeEnableBankingServer>? configure = null, RSA? registeredKey = null, string registeredAppId = AppId, bool startHost = false)
    {
        var context = new EnableBankingTestContext(registeredKey, registeredAppId, configure);
        if (startHost)
        {
            await context._host.StartAsync();
        }

        return context;
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
        Server.Dispose();
        _signingKey.Dispose();
        File.Delete(_pemPath);
    }
}
