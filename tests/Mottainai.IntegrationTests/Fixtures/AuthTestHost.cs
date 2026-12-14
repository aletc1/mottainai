using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.Authentication;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>
/// The real application on a migrated database, with the real cookie, session store, policies and middleware. There is no live provider in tests: a sign-in
/// is driven by running the real <see cref="ExternalSignInEvents"/> with the claims a validated id_token would carry (what happens between the provider and
/// the handler is covered end to end by the Playwright tests against a mock OIDC provider).
/// </summary>
public sealed class AuthTestHost : IAsyncDisposable
{
    public const string Origin = "https://mottainai.test";
    public const string AdminEmail = "admin@example.test";

    private AuthTestHost(TestDatabase database, MottainaiWebApplicationFactory factory)
    {
        Database = database;
        Factory = factory;
    }

    public TestDatabase Database { get; }

    public MottainaiWebApplicationFactory Factory { get; }

    public static async Task<AuthTestHost> CreateAsync(PostgresFixture postgres, IReadOnlyDictionary<string, string?>? settings = null, Microsoft.Extensions.Logging.ILoggerProvider? loggerProvider = null,
        Action<Microsoft.Extensions.DependencyInjection.IServiceCollection>? configureServices = null)
    {
        var database = await TestDatabase.CreateAsync(postgres);
        var all = new Dictionary<string, string?>
        {
            ["Auth:PublicOrigin"] = Origin,
            ["Auth:PlatformAdminEmails:0"] = AdminEmail,
            ["Auth:AuthRequestsPerMinute"] = "100000",
            ["Auth:InvitationRequestsPerMinute"] = "100000",
            ["RateLimits:ApiWritePerMinute"] = "100000",
            ["RateLimits:BankOperationsPerMinute"] = "100000",
            ["RateLimits:BulkChangesPerMinute"] = "100000",
            ["RateLimits:ConsentPerMinute"] = "100000",
            ["RateLimits:MarketLookupsPerMinute"] = "100000",
            ["RateLimits:SessionChecksPerMinute"] = "100000",
        };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            all[key] = value;
        }

        return new AuthTestHost(database, new MottainaiWebApplicationFactory("Production", database.ConnectionString, settings: all, loggerProvider: loggerProvider, configureServices: configureServices));
    }

    public TestBrowser NewBrowser() =>
        new(Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(Origin), AllowAutoRedirect = false, HandleCookies = false }));

    public static IEnumerable<Claim> GoogleClaims(string sub, string? email = null, bool verified = true, string? name = null) =>
        new[] { Claim("sub", sub), Claim("email", email), Claim("email_verified", email is null ? null : verified ? "true" : "false"), Claim("name", name) }.OfType<Claim>();

    public static IEnumerable<Claim> MicrosoftClaims(string tid, string oid, string? email = null, string? name = null) =>
        new[] { Claim("tid", tid), Claim("oid", oid), Claim("sub", "pairwise-" + oid), Claim("email", email), Claim("name", name) }.OfType<Claim>();

    /// <summary>Runs the real sign-in events as if the provider had answered with these claims, then does what the handler does next: issue the session or redirect.</summary>
    public async Task<ReceivedSignIn> ReceiveAsync(string provider, IEnumerable<Claim> claims, TestBrowser browser, string? intent = null)
    {
        using var scope = Factory.Services.CreateScope();
        var http = NewHttpContext(scope.ServiceProvider, browser);

        var properties = new AuthenticationProperties { RedirectUri = "/" };
        if (intent is not null)
        {
            properties.Items[SignInIntentCookie.ItemKey] = intent;
        }

        var ticket = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, "oidc")), properties, provider);
        var options = scope.ServiceProvider.GetRequiredService<IOptions<AuthOptions>>().Value;
        var context = new TicketReceivedContext(http, new AuthenticationScheme(provider, provider, typeof(OpenIdConnectHandler)), new OpenIdConnectOptions(), ticket) { ReturnUri = "/" };

        await ExternalSignInEvents.Create(provider, $"/auth/callback/{provider}", options, useManagedIdentity: false).TicketReceived(context);

        string? location;
        var signedIn = context.Result?.Handled != true;
        if (signedIn)
        {
            await http.SignInAsync(AuthSchemes.Cookie, context.Principal!, context.Properties);
            location = context.ReturnUri;
        }
        else
        {
            location = http.Response.Headers.Location.ToString();
        }

        var setCookies = http.Response.Headers.SetCookie.ToArray().Select(c => c!).ToList();
        browser.Absorb(setCookies);

        return new ReceivedSignIn(location, signedIn, setCookies);
    }

    /// <summary>Gives the browser a real session for an existing user, without going through a provider.</summary>
    public async Task<string> OpenSessionAsync(TestBrowser browser, Guid userId, Guid? tenantId)
    {
        using var scope = Factory.Services.CreateScope();
        var http = NewHttpContext(scope.ServiceProvider, browser);
        await http.SignInAsync(AuthSchemes.Cookie, SessionPrincipalFactory.Create(userId, tenantId), new AuthenticationProperties { IsPersistent = true });

        var setCookies = http.Response.Headers.SetCookie.ToArray().Select(c => c!).ToList();
        browser.Absorb(setCookies);

        return setCookies.Single(c => c.StartsWith(TestBrowser.SessionCookie + "=", StringComparison.Ordinal));
    }

    /// <summary>What <c>/auth/login</c> does with the intent cookie: read it, validate it, hand it to the OIDC state.</summary>
    public string? ConsumeIntent(TestBrowser browser)
    {
        using var scope = Factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<SignInIntentCookie>().Consume(NewHttpContext(scope.ServiceProvider, browser));
    }

    public async Task<Guid> AddUserAsync(string provider, string key, string? email = null)
    {
        var user = TenantTestData.NewUser($"user-{Guid.NewGuid():N}");
        user.Email = email;
        using (Database.AsSystem())
        {
            await using var db = Database.NewContext();
            db.Users.Add(user);
            db.UserLogins.Add(new Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid> { LoginProvider = provider, ProviderKey = key, ProviderDisplayName = provider, UserId = user.Id });
            await db.SaveChangesAsync();
        }

        return user.Id;
    }

    public async Task AddLoginAsync(Guid userId, string provider, string key)
    {
        using var scope = Database.AsSystem();
        await using var db = Database.NewContext();
        db.UserLogins.Add(new Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid> { LoginProvider = provider, ProviderKey = key, ProviderDisplayName = provider, UserId = userId });
        await db.SaveChangesAsync();
    }

    public async Task<int> CountAsync(Func<MottainaiDbContext, IQueryable<object>> query)
    {
        using var scope = Database.AsSystem();
        await using var db = Database.NewContext();
        return await query(db).CountAsync();
    }

    public async Task<int> UsersAsync() => await CountAsync(db => db.Users);

    public async Task<int> SessionsOfAsync(Guid userId) => await CountAsync(db => db.AuthSessions.Where(s => s.UserId == userId));

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }

    private static DefaultHttpContext NewHttpContext(IServiceProvider services, TestBrowser browser)
    {
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.Scheme = "https";
        http.Request.Host = new HostString("mottainai.test");
        if (browser.Cookies.Count > 0)
        {
            http.Request.Headers.Cookie = string.Join("; ", browser.Cookies.Select(c => $"{c.Key}={c.Value}"));
        }

        return http;
    }

    private static Claim? Claim(string type, string? value) => value is null ? null : new Claim(type, value);
}
