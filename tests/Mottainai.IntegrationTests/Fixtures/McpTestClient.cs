using ModelContextProtocol.Client;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>
/// The official MCP C# client, speaking Streamable HTTP to the real host in memory with a bearer token from the real authorisation server: what Claude's backend does
/// after the OAuth dance. The tests that exercise the tools use it, so the wire format, the list and call filters and the error mapping are all the real thing.
/// </summary>
public static class McpTestClient
{
    public static async Task<McpClient> ConnectAsync(AuthTestHost host, string accessToken)
    {
        var http = host.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri(AuthTestHost.Origin), AllowAutoRedirect = false });
        http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + accessToken);
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(AuthTestHost.Origin + "/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            http,
            ownsHttpClient: true);
        return await McpClient.CreateAsync(transport, cancellationToken: TestContext.Current.CancellationToken);
    }
}
