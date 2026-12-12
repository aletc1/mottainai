using System.Text.Json;
using System.Text.Json.Nodes;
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

    public static async Task<BankingTestHost> CreateAsync(
        PostgresFixture postgres, bool allowSandbox = true, Action<FakeEnableBankingServer>? configure = null, Microsoft.Extensions.Logging.ILoggerProvider? loggerProvider = null)
    {
        var bank = new FakeEnableBankingServer();
        var keyDirectory = Path.Combine(Path.GetTempPath(), $"mottainai-keys-{Guid.NewGuid():N}");
        var auth = await AuthTestHost.CreateAsync(postgres, new Dictionary<string, string?>
        {
            ["EnableBanking:BaseUrl"] = bank.Url + "/",
            ["EnableBanking:RetryDelay"] = "00:00:00.010",
            ["EnableBanking:LocalKeys:Path"] = keyDirectory,
            ["Banking:AllowSandboxConnectors"] = allowSandbox ? "true" : "false",
        }, loggerProvider);
        var host = new BankingTestHost(auth, bank, keyDirectory);
        bank.Route = host.StandardRoute;
        configure?.Invoke(bank);

        return host;
    }

    private int _sessions;

    /// <summary>The answers a well-behaved Enable Banking gives. A test overrides one with <see cref="Intercept"/>.</summary>
    public FakeResponse StandardRoute(FakeRequest request) =>
        (request.Method, request.Path) switch
        {
            ("GET", "/application") => FakeResponse.Ok(ApplicationJson(request, CallbackUrl)),
            ("GET", "/aspsps") => FakeResponse.Ok(FixturePaths.Read("synthetic", "aspsps.json")),
            ("POST", "/auth") => FakeResponse.Ok("""{"url":"https://bank.example/authorise?x=1","authorization_id":"auth-1","psu_id_hash":"h"}"""),
            ("POST", "/sessions") => FakeResponse.Ok(SessionJson($"sess-{Interlocked.Increment(ref _sessions)}", ["HASH-ACCOUNT-1"])),
            ("DELETE", var path) when path.StartsWith("/sessions/", StringComparison.Ordinal) => FakeResponse.Ok("{}"),
            _ => FakeResponse.Error(404, "NOT_FOUND"),
        };

    /// <summary>Answers what the handler gives and falls back to <see cref="StandardRoute"/> for everything else (the handler returns null for a request it does not care about).</summary>
    public void Intercept(Func<FakeRequest, FakeResponse?> handler) => Bank.Route = request => handler(request) ?? StandardRoute(request);

    /// <summary>The <c>state</c> the app sent in its last <c>POST /auth</c>: what the bank hands back untouched in the redirect.</summary>
    public string SentState() =>
        JsonDocument.Parse(Bank.Requests.Last(r => r.Method == "POST" && r.Path == "/auth").Body).RootElement.GetProperty("state").GetString()!;

    public int Calls(string method, string path) => Bank.Requests.Count(r => r.Method == method && r.Path == path);

    /// <summary>A <c>POST /sessions</c> answer built from the captured Mock ASPSP one: a new session id and one account per identification hash.</summary>
    public static string SessionJson(string sessionId, string[] identificationHashes, string currency = "DKK")
    {
        var session = JsonNode.Parse(FixturePaths.Read("mock-aspsp", "session.json"))!.AsObject();
        session["session_id"] = sessionId;
        var accounts = new JsonArray();
        foreach (var hash in identificationHashes)
        {
            accounts.Add(new JsonObject
            {
                ["uid"] = $"uid-{sessionId}-{hash}",
                ["identification_hash"] = hash,
                ["cash_account_type"] = "CACC",
                ["currency"] = currency,
                ["product"] = null,
            });
        }

        session["accounts"] = accounts;

        return session.ToJsonString();
    }

    /// <summary>A connector that has been through the whole wizard, owned by the person behind the browser.</summary>
    public async Task<Guid> ActivateConnectorAsync(TestBrowser browser, string name = "Conector", int? capacity = null)
    {
        var created = await browser.PostAsync("/api/connectors", new { name, capacity });
        created.StatusCode.ShouldBe(System.Net.HttpStatusCode.Created);
        var id = (await TestBrowser.ReadJsonAsync(created)).GetProperty("id").GetGuid();
        (await browser.PostAsync($"/api/connectors/{id}/key")).StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        var certificate = await (await browser.GetAsync($"/api/connectors/{id}/certificate")).Content.ReadAsStringAsync();
        RegisterApplication($"app-{id:N}", certificate);
        (await browser.PostAsync($"/api/connectors/{id}/validate", new { applicationId = $"app-{id:N}" })).StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);

        return id;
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
