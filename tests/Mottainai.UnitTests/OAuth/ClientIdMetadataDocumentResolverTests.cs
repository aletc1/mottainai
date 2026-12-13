using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.Authentication;
using Mottainai.Web.Infrastructure.OAuth;
using NSubstitute;
using OpenIddict.Abstractions;

namespace Mottainai.UnitTests.OAuth;

/// <summary>The budgets of the metadata fetch (a review finding): what they count, what they must never count, and that a refusal they cause is not remembered against the client.</summary>
public class ClientIdMetadataDocumentResolverTests
{
    private const string ClientId = "https://claude.ai/oauth/mcp-oauth-client-metadata";

    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 13, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Stub(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Fetches { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Fetches++;
            return Task.FromResult(respond());
        }
    }

    private static HttpResponseMessage Valid(string? clientId = null) => new(HttpStatusCode.OK)
    {
        Content = new StringContent($$"""{"client_id":"{{clientId ?? ClientId}}","client_name":"Claude","redirect_uris":["https://claude.ai/api/mcp/auth_callback"]}""", Encoding.UTF8, "application/json"),
    };

    private sealed record Rig(ClientIdMetadataDocumentResolver Resolver, FakeClock Clock, McpClientBudgets Budgets, IOpenIddictApplicationManager Applications, Stub Http);

    private static Rig NewRig(Func<HttpResponseMessage>? respond = null, params string[] trusted)
    {
        var clock = new FakeClock();
        var applications = Substitute.For<IOpenIddictApplicationManager>();
        var http = new Stub(respond ?? (() => Valid()));
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(ClientIdMetadataDocumentResolver.HttpClientName).Returns(_ => new HttpClient(http, disposeHandler: false));
        var scopes = new ServiceCollection().AddSingleton(applications).BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        var budgets = new McpClientBudgets(clock);
        var resolver = new ClientIdMetadataDocumentResolver(
            scopes, factory, Options.Create(new McpOptions { AllowedMetadataHosts = ["claude.ai"], TrustedMetadataClientIds = [.. trusted] }),
            new McpUrls(Options.Create(new AuthOptions { PublicOrigin = "https://mottainai.test" })), budgets, clock);
        return new Rig(resolver, clock, budgets, applications, http);
    }

    private static void Exhaust(FixedWindowBudget budget)
    {
        while (budget.TryTake())
        {
        }
    }

    [Fact]
    public async Task ARefusalCausedByTheBudget_IsNotRememberedAgainstTheClient()
    {
        var rig = NewRig();
        Exhaust(rig.Budgets.Fetches);

        var busy = await rig.Resolver.ResolveAsync(ClientId, CancellationToken.None);
        rig.Clock.Now += TimeSpan.FromSeconds(61);
        var later = await rig.Resolver.ResolveAsync(ClientId, CancellationToken.None);

        busy.Ok.ShouldBeFalse();
        busy.Reason.ShouldBe("metadata-fetch-budget-exceeded");
        later.Ok.ShouldBeTrue("a minute later the budget is back, and nothing was remembered against the client");
        rig.Http.Fetches.ShouldBe(1);
    }

    [Fact]
    public async Task AFailureOfClaudesOwnSharedId_IsNeverRemembered_SoOneBlipCannotLockOutEveryFamily()
    {
        var failing = true;
        var rig = NewRig(() => failing ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : Valid(), ClientId);

        var blip = await rig.Resolver.ResolveAsync(ClientId, CancellationToken.None);
        failing = false;
        var next = await rig.Resolver.ResolveAsync(ClientId, CancellationToken.None);

        blip.Ok.ShouldBeFalse();
        next.Ok.ShouldBeTrue("the very next request is served: nothing was remembered against the shared id");
        rig.Http.Fetches.ShouldBe(2);
    }

    [Fact]
    public async Task AFailureWhileTheCallerHungUp_IsNotRememberedAgainstTheClient()
    {
        var rig = NewRig(() => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();

        await rig.Resolver.ResolveAsync(ClientId, aborted.Token).ContinueWith(_ => { }, TaskScheduler.Default);
        var later = await rig.Resolver.ResolveAsync(ClientId, CancellationToken.None);

        later.Reason.ShouldBe("metadata-document-not-ok");
        rig.Http.Fetches.ShouldBe(1, "the aborted attempt left nothing behind, so the next one fetched");
    }

    [Fact]
    public async Task ARealFailure_IsRemembered_SoARetryCostsNoFetch()
    {
        var rig = NewRig(() => new HttpResponseMessage(HttpStatusCode.NotFound));

        var first = await rig.Resolver.ResolveAsync(ClientId, CancellationToken.None);
        var second = await rig.Resolver.ResolveAsync(ClientId, CancellationToken.None);

        first.Reason.ShouldBe("metadata-document-not-ok");
        second.Reason.ShouldBe("metadata-document-not-ok");
        rig.Http.Fetches.ShouldBe(1);
    }

    [Fact]
    public async Task JunkOnAnAllowedHost_CostsFetches_NeverNewClientPermits()
    {
        var rig = NewRig(() => new HttpResponseMessage(HttpStatusCode.NotFound));

        for (var i = 0; i < 10; i++)
        {
            await rig.Resolver.ResolveAsync($"https://claude.ai/oauth/junk-{i}", CancellationToken.None);
        }

        Enumerable.Range(0, 30).All(_ => rig.Budgets.NewDocumentClients.TryTake()).ShouldBeTrue("not one permit was spent on a document that never validated");
    }

    [Fact]
    public async Task ADocumentThatValidates_SpendsOnePermit_AndStopsWhenTheyAreGone()
    {
        var rig = NewRig();
        Exhaust(rig.Budgets.NewDocumentClients);

        var result = await rig.Resolver.ResolveAsync(ClientId, CancellationToken.None);

        result.Ok.ShouldBeFalse();
        result.Reason.ShouldBe("new-client-budget-exceeded");
        await rig.Applications.DidNotReceive().CreateAsync(Arg.Any<OpenIddictApplicationDescriptor>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DynamicRegistrations_CannotUseUpTheBudgetOfMetadataDocuments()
    {
        var rig = NewRig();
        Exhaust(rig.Budgets.NewRegisteredClients);

        var result = await rig.Resolver.ResolveAsync(ClientId, CancellationToken.None);

        result.Ok.ShouldBeTrue();
        await rig.Applications.Received(1).CreateAsync(Arg.Any<OpenIddictApplicationDescriptor>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ATrustedClientId_IsNeverStoppedByTheBudgets_ButIsStillFullyValidated()
    {
        var rig = NewRig(null, ClientId);
        Exhaust(rig.Budgets.Fetches);
        Exhaust(rig.Budgets.NewDocumentClients);

        (await rig.Resolver.ResolveAsync(ClientId, CancellationToken.None)).Ok.ShouldBeTrue();

        var mismatched = NewRig(() => Valid("https://claude.ai/oauth/other"), ClientId);
        (await mismatched.Resolver.ResolveAsync(ClientId, CancellationToken.None)).Reason.ShouldBe("metadata-document-client-id-mismatch");
    }

    [Fact]
    public async Task AnUntrustedId_IsStillStopped_WhenTheBudgetsAreGone()
    {
        var rig = NewRig(null, ClientId);
        Exhaust(rig.Budgets.Fetches);

        var result = await rig.Resolver.ResolveAsync("https://claude.ai/oauth/someone-else", CancellationToken.None);

        result.Reason.ShouldBe("metadata-fetch-budget-exceeded");
        rig.Http.Fetches.ShouldBe(0);
    }
}
