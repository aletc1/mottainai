using System.Collections.Concurrent;
using System.Diagnostics;
using Mottainai.IntegrationTests.EnableBanking;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Banking;

/// <summary>
/// Invariant 7 across the whole connection flow: the one-time authorisation code, the <c>state</c> and the JWTs reach no log line, exception or trace tag, on success and on every way the callback is
/// refused. The redirect is the sensitive moment: both secrets are in its query string.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public class BankingLogGuardTests(PostgresFixture postgres)
{
    private const string CodeSentinel = "SENTINEL-CODE-K3-0123456789";

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheCodeTheStateAndTheTokens_NeverReachLogsOrTraces()
    {
        var logs = new CapturingLoggerProvider();
        var tags = new ConcurrentQueue<string>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                foreach (var tag in activity.Tags)
                {
                    tags.Enqueue($"{tag.Key}={tag.Value}");
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        await using var host = await BankingTestHost.CreateAsync(postgres, loggerProvider: logs);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(browser);
        var started = await browser.PostAsync("/api/bank-connections", new { connectorId = connector, aspspName = "Mock ASPSP", country = "ES", psuType = "personal" });
        started.EnsureSuccessStatusCode();
        var state = host.SentState();

        // The genuine callback, a replay of it, a bank error, a forged state, and one from a browser with no session.
        await browser.GetAsync($"/banking/callback?code={CodeSentinel}&state={state}");
        await browser.GetAsync($"/banking/callback?code={CodeSentinel}&state={state}");
        await browser.GetAsync($"/banking/callback?code={CodeSentinel}&error=access_denied&state={state}");
        await browser.GetAsync($"/banking/callback?code={CodeSentinel}&state=FORGED-{state[..30]}");
        await host.Auth.NewBrowser().GetAsync($"/banking/callback?code={CodeSentinel}&state={state}");
        await browser.PostAsync("/api/bank-connections/complete", new { code = CodeSentinel, state });

        var everything = logs.Entries.Concat(tags).ToList();
        everything.ShouldNotBeEmpty();
        everything.ShouldAllBe(entry => !entry.Contains(CodeSentinel, StringComparison.Ordinal), "the authorisation code is in a log line or a trace tag");
        everything.ShouldAllBe(entry => !entry.Contains(state, StringComparison.Ordinal), "the state is in a log line or a trace tag");
        everything.ShouldAllBe(entry => !entry.Contains("Bearer ", StringComparison.Ordinal) && !entry.Contains("eyJ", StringComparison.Ordinal), "a JWT is in a log line or a trace tag");
    }
}
