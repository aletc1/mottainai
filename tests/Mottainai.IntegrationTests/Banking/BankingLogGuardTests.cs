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

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASearchText_NeverReachesLogsOrTraces()
    {
        // The movements' search text travels in the query string. The OpenTelemetry instrumentation records url.query with every value redacted ("?q=Redacted") by default; this keeps it that way
        // (turning that off, or logging requests, would fail here).
        const string search = "SENTINEL-SEARCH-Q9-ACME";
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

        (await browser.GetAsync($"/api/transactions?q={search}")).EnsureSuccessStatusCode();
        await browser.GetAsync($"/transactions?q={search}");

        var everything = logs.Entries.Concat(tags).ToList();
        everything.ShouldContain(entry => entry.StartsWith("url.path=/api/transactions", StringComparison.Ordinal), "the request was not traced, so the test proves nothing");
        everything.ShouldAllBe(entry => !entry.Contains(search, StringComparison.Ordinal), "the search text is in a log line or a trace tag");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WhatAnImportStores_AndWhatFailsInIt_NeverReachesLogsOrTraces()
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
        host.ExtraBookedItems.Add("""
            {"entry_reference":"SENTINEL-REF-U1","transaction_amount":{"currency":"DKK","amount":"98765.43"},"credit_debit_indicator":"DBIT","status":"BOOK","booking_date":"2021-09-15",
            "creditor":{"name":"SENTINEL-NAME-Q7"},"creditor_account":{"iban":"ES9121000418450200051332"},"remittance_information":["SENTINEL-REMIT-Z9"]}
            """);
        host.ServeMockAspsp();
        var connectionId = await host.ConnectBankAsync(browser, connector);
        await host.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
        (await host.Database.ScalarAsync<string>($"SELECT status FROM sync_runs WHERE bank_connection_id = '{connectionId}'")).ShouldBe("Succeeded");

        // A failing import too: the bank refuses with text that echoes what it was asked about.
        host.ServeMockAspsp(r => r.Path.EndsWith("/transactions", StringComparison.Ordinal) ? new FakeResponse(422, """{"message":"SENTINEL-ERROR-TEXT-M8 98765.43","error":"WRONG_REQUEST_PARAMETERS","detail":"SENTINEL-NAME-Q7"}""") : null);
        await browser.PostAsync($"/api/bank-connections/{connectionId}/sync");
        await host.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);

        var everything = logs.Entries.Concat(tags).ToList();
        foreach (var sentinel in new[] { "SENTINEL-REF-U1", "SENTINEL-NAME-Q7", "SENTINEL-REMIT-Z9", "SENTINEL-ERROR-TEXT-M8", "ES9121000418450200051332", "98765.43", "DK7799990000000001" })
        {
            everything.ShouldAllBe(entry => !entry.Contains(sentinel, StringComparison.Ordinal), $"{sentinel} is in a log line or a trace tag");
        }

        // The stored payload keeps no full IBAN either.
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM transactions WHERE raw::text LIKE '%ES9121000418450200051332%'")).ShouldBe(0);
        (await host.Database.ScalarAsync<string>("SELECT description FROM transactions WHERE entry_reference = 'SENTINEL-REF-U1'")).ShouldBe("SENTINEL-REMIT-Z9");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AScheduledWindow_ItsRetries_AndTheirFailures_NeverCarryFinancialDataToLogsOrTraces()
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
        var local = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow.AddMinutes(-5), Mottainai.Web.Infrastructure.Banking.Sync.SyncTimeZone.Resolve("Europe/Madrid"));

        await using var host = await BankingTestHost.CreateAsync(
            postgres, loggerProvider: logs, settings: new Dictionary<string, string?> { ["Sync:Windows:0"] = local.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), ["Sync:UnattendedDailyLimit"] = "10" });
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(browser);
        host.ExtraBookedItems.Add("""
            {"entry_reference":"SENTINEL-REF-U1","transaction_amount":{"currency":"DKK","amount":"98765.43"},"credit_debit_indicator":"DBIT","status":"BOOK","booking_date":"2021-09-15",
            "creditor":{"name":"SENTINEL-NAME-Q7"},"creditor_account":{"iban":"ES9121000418450200051332"},"remittance_information":["SENTINEL-REMIT-Z9"]}
            """);
        host.PendingPage = """{"transactions":[{"transaction_amount":{"currency":"DKK","amount":"98765.43"},"credit_debit_indicator":"DBIT","status":"PDNG","booking_date":"2021-09-14","remittance_information":["SENTINEL-REMIT-Z9"]}]}""";
        host.ServeMockAspsp();
        var connectionId = await host.ConnectBankAsync(browser, connector);
        await host.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
        await host.Database.ExecuteAsync($"UPDATE bank_connections SET valid_until = now() + interval '2 days' WHERE id = '{connectionId}'");

        // The window with the data coming back changed (the hold gone, a booked row missing), then a bank that fails with text echoing what it was asked about, until it needs attention.
        host.PendingPage = """{"transactions":[]}""";
        host.ExtraBookedItems.Clear();
        var now = DateTimeOffset.UtcNow;
        await host.Windows.PlanDueWindowAsync(now, TestContext.Current.CancellationToken);
        await host.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
        host.ServeMockAspsp(r => r.Path.EndsWith("/transactions", StringComparison.Ordinal) ? new FakeResponse(503, """{"message":"SENTINEL-ERROR-TEXT-M8 98765.43","error":"ASPSP_ERROR","detail":"SENTINEL-NAME-Q7"}""") : null);
        for (var i = 0; i < 3; i++)
        {
            await host.Database.ExecuteAsync($"UPDATE bank_connections SET next_attempt_at = now() - interval '1 minute' WHERE id = '{connectionId}'");
            await host.Windows.QueueRetriesAsync(now, TestContext.Current.CancellationToken);
            await host.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
        }

        await host.Windows.CloseFinishedWindowsAsync(now, TestContext.Current.CancellationToken);

        var everything = logs.Entries.Concat(tags).ToList();
        everything.ShouldContain(entry => entry.Contains("ConnectionNeedsAttention", StringComparison.Ordinal), "the alert path did not run, so the test proves nothing");
        foreach (var sentinel in new[] { "SENTINEL-REF-U1", "SENTINEL-NAME-Q7", "SENTINEL-REMIT-Z9", "SENTINEL-ERROR-TEXT-M8", "ES9121000418450200051332", "98765.43", "DK7799990000000001" })
        {
            everything.ShouldAllBe(entry => !entry.Contains(sentinel, StringComparison.Ordinal), $"{sentinel} is in a log line or a trace tag");
        }

        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM audit_log WHERE details::text LIKE '%SENTINEL%' OR details::text LIKE '%98765%'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM sync_runs WHERE error_code LIKE '%SENTINEL%'")).ShouldBe(0);
    }
}
