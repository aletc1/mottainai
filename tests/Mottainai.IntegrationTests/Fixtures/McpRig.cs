using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Mottainai.IntegrationTests.Classification;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>
/// A family with real data (the S8 harness) behind the real host, and an MCP connection to it made the way Claude makes one: a client registered, a person's consent,
/// the code exchanged, the token presented over Streamable HTTP by the official client.
/// </summary>
public sealed class McpRig : IAsyncDisposable
{
    private McpRig(AuthTestHost host, ClassificationHarness family, TestBrowser browser, OAuthTestClient oauth)
    {
        Host = host;
        Family = family;
        Browser = browser;
        OAuth = oauth;
    }

    public AuthTestHost Host { get; }

    public ClassificationHarness Family { get; }

    public TestBrowser Browser { get; }

    public OAuthTestClient OAuth { get; }

    public McpClient? Client { get; private set; }

    public OAuthTestClient.Tokens? Tokens { get; private set; }

    public static async Task<McpRig> CreateAsync(PostgresFixture postgres, IReadOnlyDictionary<string, string?>? settings = null, string scopes = "finance.read finance.write offline_access", Microsoft.Extensions.Logging.ILoggerProvider? loggerProvider = null,
        Action<Microsoft.Extensions.DependencyInjection.IServiceCollection>? configureServices = null)
    {
        var host = await AuthTestHost.CreateAsync(postgres, settings, loggerProvider, configureServices);
        var family = await ClassificationHarness.CreateAsync(host.Database, "Mcp");
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, family.UserId, family.TenantId);
        await OAuthTestClient.RegisterClientAsync(host);
        var rig = new McpRig(host, family, browser, new OAuthTestClient(host));
        await rig.ConnectAsync(scopes);
        return rig;
    }

    /// <summary>A new connection (a new authorisation, as Claude makes one per connector) with the given scopes.</summary>
    public async Task<McpClient> ConnectAsync(string scopes)
    {
        var oauth = new OAuthTestClient(Host);
        Tokens = await oauth.ConnectAsync(Browser, Family.UserId, Family.TenantId, scopes);
        Client = await McpTestClient.ConnectAsync(Host, Tokens.AccessToken);
        return Client;
    }

    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async Task<CallToolResult> CallAsync(string tool, Dictionary<string, object?>? arguments = null, McpClient? client = null) =>
        await (client ?? Client!).CallToolAsync(tool, arguments, cancellationToken: Ct);

    public static string TextOf(CallToolResult result) => string.Join("\n", result.Content.OfType<TextContentBlock>().Select(c => c.Text));

    /// <summary>The result of a call that must have worked, as JSON.</summary>
    public async Task<JsonElement> JsonAsync(string tool, Dictionary<string, object?>? arguments = null, McpClient? client = null)
    {
        var result = await CallAsync(tool, arguments, client);
        result.IsError.ShouldNotBe(true, TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement.Clone();
    }

    /// <summary>The message of a call that must have been refused.</summary>
    public async Task<string> RefusalAsync(string tool, Dictionary<string, object?>? arguments = null, McpClient? client = null)
    {
        var result = await CallAsync(tool, arguments, client);
        result.IsError.ShouldBe(true, "expected a refusal but got: " + TextOf(result));
        return TextOf(result);
    }

    // ---- Seeding, the way a person would: nodes by path, a change set applied ----

    public async Task<Guid> NodeAsync(TreeKind kind, string path)
    {
        var created = await Family.AskAsync(m => m.Send(new CreateNode(kind, null, null, path, null, null, null, ChangeOrigin.Ui), Ct));
        created.IsSuccess.ShouldBeTrue(created.Code);
        return created.Value!.Id;
    }

    /// <summary>Puts movements in a category (and tags) through a real change set, so provenance and the change-set tables are what production writes.</summary>
    public async Task ClassifyAsync(Guid categoryId, IEnumerable<Guid> transactionIds, params Guid[] tagIds)
    {
        var proposed = await Family.AskAsync(m => m.Send(
            new ProposeReclassification([.. transactionIds], null, new Web.Application.Classification.ManualChange(categoryId, null, tagIds, [], false), ChangeOrigin.Ui), Ct));
        proposed.IsSuccess.ShouldBeTrue(proposed.Code);
        var applied = await Family.AskAsync(m => m.Send(new ApplyChangeSet(proposed.Value!.Id, ChangeOrigin.Ui), Ct));
        applied.IsSuccess.ShouldBeTrue(applied.Code);
    }

    public async ValueTask DisposeAsync()
    {
        if (Client is not null)
        {
            await Client.DisposeAsync();
        }

        await Family.DisposeAsync();
        await Host.DisposeAsync();
    }
}
