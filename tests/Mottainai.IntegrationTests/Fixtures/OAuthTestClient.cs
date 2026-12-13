using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Application.OAuth;
using Mottainai.Web.Infrastructure.OAuth;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>
/// Plays the part of an MCP client (Claude) and of the person's browser against the real host: registers a public client, drives <c>/oauth/authorize</c> with a
/// consent ticket minted the way the consent API will mint it, and exchanges the code. The consent screen itself is covered by its own tests and by Playwright.
/// </summary>
public sealed class OAuthTestClient(AuthTestHost host)
{
    public const string ClientId = "mcp-test-client";
    public const string RedirectUri = "https://claude.test/api/mcp/auth_callback";
    public static readonly string Resource = AuthTestHost.Origin + "/mcp";

    public string Verifier { get; } = Base64Url(RandomNumberGenerator.GetBytes(32));

    public string Challenge => Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier)));

    /// <summary>Registers a client that may ask for every scope this server has; a connection still gets only the scopes it is granted at consent.</summary>
    public static Task RegisterClientAsync(AuthTestHost host, string clientId = ClientId, params string[] redirectUris) =>
        RegisterClientWithScopesAsync(host, McpScopes.All, clientId, redirectUris);

    /// <summary>A client registered with exactly these scopes: with the finance ones only, it is a client registered before the market scopes existed.</summary>
    public static async Task RegisterClientWithScopesAsync(AuthTestHost host, IEnumerable<string> scopes, string clientId = ClientId, params string[] redirectUris)
    {
        using var scope = host.Factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientType = ClientTypes.Public,
            ConsentType = ConsentTypes.Explicit,
            DisplayName = "Test client",
            Permissions =
            {
                Permissions.Endpoints.Authorization, Permissions.Endpoints.Token, Permissions.Endpoints.Revocation,
                Permissions.GrantTypes.AuthorizationCode, Permissions.GrantTypes.RefreshToken, Permissions.ResponseTypes.Code,
                Permissions.Prefixes.Resource + Resource,
            },
            Requirements = { Requirements.Features.ProofKeyForCodeExchange },
        };
        foreach (var permitted in scopes)
        {
            descriptor.Permissions.Add(Permissions.Prefixes.Scope + permitted);
        }

        foreach (var uri in redirectUris.Length == 0 ? [RedirectUri] : redirectUris)
        {
            descriptor.RedirectUris.Add(new Uri(uri));
        }

        await manager.CreateAsync(descriptor);
    }

    public string AuthorizeUrl(string scope = "finance.read finance.write offline_access", string clientId = ClientId, string redirectUri = RedirectUri, string state = "state-1", string? resource = null) =>
        "/oauth/authorize?" + string.Join('&', new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = scope,
            ["state"] = state,
            ["code_challenge"] = Challenge,
            ["code_challenge_method"] = "S256",
            ["resource"] = resource ?? Resource,
        }.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));

    /// <summary>What the consent API will do on Approve: store a ticket bound to this exact request and put its value in the browser's cookie.</summary>
    public async Task GiveConsentAsync(TestBrowser browser, Guid userId, Guid tenantId, string scopes = "finance.read finance.write offline_access", string clientId = ClientId, string redirectUri = RedirectUri, string? challenge = null)
    {
        var tickets = host.Factory.Services.GetRequiredService<IConsentTickets>();
        var cookie = host.Factory.Services.GetRequiredService<ConsentTicketCookie>();
        var value = await tickets.CreateAsync(new ConsentGrant(userId, tenantId, clientId, redirectUri, challenge ?? Challenge, scopes.Split(' ')), CancellationToken.None);
        browser.SetCookie(cookie.Name, value);
    }

    public async Task<string> AuthorizeCodeAsync(TestBrowser browser, string? url = null)
    {
        var response = await browser.GetAsync(url ?? AuthorizeUrl());
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.Redirect, "authorize should redirect to the client");
        var location = response.Headers.Location!;
        location.ToString().ShouldStartWith(RedirectUri);
        var query = System.Web.HttpUtility.ParseQueryString(location.Query);
        return query["code"] ?? throw new InvalidOperationException("No code in " + location);
    }

    public async Task<HttpResponseMessage> TokenAsync(IEnumerable<KeyValuePair<string, string>> form)
    {
        using var client = host.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri(AuthTestHost.Origin), AllowAutoRedirect = false });
        return await client.PostAsync("/oauth/token", new FormUrlEncodedContent(form));
    }

    public Task<HttpResponseMessage> ExchangeCodeAsync(string code, string clientId = ClientId, string redirectUri = RedirectUri, string? verifier = null) =>
        TokenAsync(
        [
            new("grant_type", "authorization_code"), new("code", code), new("client_id", clientId), new("redirect_uri", redirectUri),
            new("code_verifier", verifier ?? Verifier), new("resource", Resource),
        ]);

    public Task<HttpResponseMessage> RefreshAsync(string refreshToken, string clientId = ClientId) =>
        TokenAsync([new("grant_type", "refresh_token"), new("refresh_token", refreshToken), new("client_id", clientId)]);

    /// <summary>Registers the client, signs the person in, approves and exchanges the code: the access and refresh tokens of a fresh connection.</summary>
    public async Task<Tokens> ConnectAsync(TestBrowser browser, Guid userId, Guid tenantId, string scopes = "finance.read finance.write offline_access")
    {
        await GiveConsentAsync(browser, userId, tenantId, scopes);
        var code = await AuthorizeCodeAsync(browser, AuthorizeUrl(scopes));
        var response = await ExchangeCodeAsync(code);
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadTokensAsync(response);
    }

    public static async Task<Tokens> ReadTokensAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new Tokens(json.GetProperty("access_token").GetString()!, json.TryGetProperty("refresh_token", out var r) ? r.GetString() : null, json.GetProperty("scope").GetString());
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public sealed record Tokens(string AccessToken, string? RefreshToken, string? Scope);
}
