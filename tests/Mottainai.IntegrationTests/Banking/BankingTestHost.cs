using System.Text.Json;
using Mottainai.IntegrationTests.EnableBanking;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Banking;

/// <summary>
/// The real application with the real signer and key service (local PEM files in a temporary folder, like the end-to-end stack) pointed at a fake Enable Banking that verifies every JWT.
/// A person's trip to the Control Panel is <see cref="RegisterApplication"/>.
/// </summary>
internal sealed class BankingTestHost : IAsyncDisposable
{
    private BankingTestHost(AuthTestHost auth, FakeEnableBankingServer bank, string keyDirectory)
    {
        Auth = auth;
        Bank = bank;
        KeyDirectory = keyDirectory;
    }

    public AuthTestHost Auth { get; }

    public FakeEnableBankingServer Bank { get; }

    public string KeyDirectory { get; }

    public static string CallbackUrl => AuthTestHost.Origin + "/banking/callback";

    public TestDatabase Database => Auth.Database;

    public static async Task<BankingTestHost> CreateAsync(PostgresFixture postgres, bool allowSandbox = true, Action<FakeEnableBankingServer>? configure = null)
    {
        var bank = new FakeEnableBankingServer();
        var keyDirectory = Path.Combine(Path.GetTempPath(), $"mottainai-keys-{Guid.NewGuid():N}");
        var auth = await AuthTestHost.CreateAsync(postgres, new Dictionary<string, string?>
        {
            ["EnableBanking:BaseUrl"] = bank.Url + "/",
            ["EnableBanking:RetryDelay"] = "00:00:00.010",
            ["EnableBanking:LocalKeys:Path"] = keyDirectory,
            ["Banking:AllowSandboxConnectors"] = allowSandbox ? "true" : "false",
        });
        var host = new BankingTestHost(auth, bank, keyDirectory);
        bank.Route = request => request.Path == "/application"
            ? FakeResponse.Ok(ApplicationJson(request, CallbackUrl))
            : FakeResponse.Error(404, "NOT_FOUND");
        configure?.Invoke(bank);

        return host;
    }

    /// <summary>What <c>GET /application</c> answers for a registered application.</summary>
    public static string ApplicationJson(FakeRequest request, string redirectUrl, string environment = "SANDBOX", bool active = true)
    {
        var kid = JsonDocument.Parse(Convert.FromBase64String(PadBase64(request.Header("authorization")!.Split('.')[0].Split(' ').Last()))).RootElement.GetProperty("kid").GetString();

        return JsonSerializer.Serialize(new
        {
            name = "Connector",
            description = "test",
            kid,
            environment,
            redirect_urls = new[] { redirectUrl },
            active,
            countries = new[] { "ES" },
            services = new[] { "AIS" },
        });
    }

    /// <summary>The person uploads the public certificate in the Control Panel and gets this application id.</summary>
    public void RegisterApplication(string applicationId, string certificatePem) => Bank.Register(applicationId, certificatePem);

    public async Task<TestBrowser> SignInAsync(Guid userId, Guid tenantId)
    {
        var browser = Auth.NewBrowser();
        await Auth.OpenSessionAsync(browser, userId, tenantId);

        return browser;
    }

    public async ValueTask DisposeAsync()
    {
        await Auth.DisposeAsync();
        Bank.Dispose();
        if (Directory.Exists(KeyDirectory))
        {
            Directory.Delete(KeyDirectory, recursive: true);
        }
    }

    // A JWT header is base64url without padding.
    private static string PadBase64(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');

        return base64.PadRight(base64.Length + (4 - (base64.Length % 4)) % 4, '=');
    }
}
