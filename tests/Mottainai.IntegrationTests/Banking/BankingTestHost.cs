using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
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
        PostgresFixture postgres, bool allowSandbox = true, Action<FakeEnableBankingServer>? configure = null, Microsoft.Extensions.Logging.ILoggerProvider? loggerProvider = null,
        IReadOnlyDictionary<string, string?>? settings = null, Action<Microsoft.Extensions.DependencyInjection.IServiceCollection>? configureServices = null)
    {
        var bank = new FakeEnableBankingServer();
        var keyDirectory = Path.Combine(Path.GetTempPath(), $"mottainai-keys-{Guid.NewGuid():N}");
        var all = new Dictionary<string, string?>
        {
            ["EnableBanking:BaseUrl"] = bank.Url + "/",
            ["EnableBanking:RetryDelay"] = "00:00:00.010",
            ["EnableBanking:LocalKeys:Path"] = keyDirectory,
            ["Banking:AllowSandboxConnectors"] = allowSandbox ? "true" : "false",
        };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            all[key] = value;
        }

        var auth = await AuthTestHost.CreateAsync(postgres, all, loggerProvider, configureServices);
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

    public Mottainai.Web.Infrastructure.Banking.Import.ImportQueueProcessor Processor =>
        Auth.Factory.Services.GetRequiredService<Mottainai.Web.Infrastructure.Banking.Import.ImportQueueProcessor>();

    public Mottainai.Web.Infrastructure.Banking.Sync.SyncWindowService Windows =>
        Auth.Factory.Services.GetRequiredService<Mottainai.Web.Infrastructure.Banking.Sync.SyncWindowService>();

    /// <summary>Pending movements the fake bank returns for <c>transaction_status=PDNG</c>.</summary>
    public string PendingPage { get; set; } = """{"transactions":[]}""";

    /// <summary>The captured account has one IBAN. By default every account gets its own (derived from its uid); a test of the same account reached twice turns this on.</summary>
    public bool EveryAccountHasTheSameIban { get; set; }

    /// <summary>Booked movements the fake bank returns in addition to the captured ones (on the first page).</summary>
    public List<string> ExtraBookedItems { get; } = [];

    /// <summary>
    /// Serves the captured Mock ASPSP account (details, balances, six pages of 55 movements between 2021-01-13 and 2021-09-14, in DKK) for every account of every session, and nothing pending.
    /// <paramref name="special"/> answers first; return null to let the captured data through.
    /// </summary>
    public void ServeMockAspsp(Func<FakeRequest, FakeResponse?>? special = null)
    {
        var pages = FixturePaths.MockAspspPages();
        var next = pages.Select((json, index) => (Key: JsonDocument.Parse(json).RootElement.GetProperty("continuation_key").GetString(), Index: index))
            .Where(p => p.Key is not null)
            .ToDictionary(p => p.Key!, p => pages[p.Index + 1]);
        Intercept(request =>
        {
            if (special?.Invoke(request) is { } custom)
            {
                return custom;
            }

            if (request.Method != "GET")
            {
                return null;
            }

            if (request.Path.EndsWith("/details", StringComparison.Ordinal))
            {
                var details = FixturePaths.Read("mock-aspsp", "acc01", "details.json");

                return FakeResponse.Ok(EveryAccountHasTheSameIban ? details : details.Replace("DK7799990000000001", "DK77" + OwnDigits(request.Path), StringComparison.Ordinal));
            }

            if (request.Path.EndsWith("/balances", StringComparison.Ordinal))
            {
                return FakeResponse.Ok(FixturePaths.Read("mock-aspsp", "acc01", "balances.json"));
            }

            if (!request.Path.EndsWith("/transactions", StringComparison.Ordinal))
            {
                return null;
            }

            if (request.Parameter("transaction_status") == "PDNG")
            {
                return FakeResponse.Ok(PendingPage);
            }

            if (request.Parameter("continuation_key") is { } key)
            {
                return FakeResponse.Ok(next[key]);
            }

            var first = JsonNode.Parse(pages[0])!.AsObject();
            foreach (var extra in ExtraBookedItems)
            {
                first["transactions"]!.AsArray().Add(JsonNode.Parse(extra));
            }

            return FakeResponse.Ok(first.ToJsonString());
        });
    }

    // 14 digits that depend only on the account's uid, so two accounts differ and one account is always the same.
    private static string OwnDigits(string path) => path.Aggregate(7L, (hash, c) => ((hash * 31) + c) % 100_000_000_000_000L).ToString("D14", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Connects a bank through the whole flow (start, the bank's redirect) and returns the connection.</summary>
    public async Task<Guid> ConnectBankAsync(TestBrowser browser, Guid connectorId, string bank = "Mock ASPSP")
    {
        var started = await browser.PostAsync("/api/bank-connections", new { connectorId, aspspName = bank, country = "ES", psuType = "personal" });
        started.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        var request = new HttpRequestMessage(HttpMethod.Get, $"/banking/callback?code=code-{Guid.NewGuid():N}&state={SentState()}");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "cross-site");
        var callback = await browser.SendAsync(request);
        callback.StatusCode.ShouldBe(System.Net.HttpStatusCode.Found);
        var location = callback.Headers.Location!.ToString();
        location.ShouldStartWith(AuthTestHost.Origin + "/banks/");

        return Guid.Parse(location[(location.LastIndexOf('/') + 1)..]);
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
