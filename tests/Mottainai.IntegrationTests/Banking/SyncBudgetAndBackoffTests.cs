using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.EnableBanking;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Application.Tenancy;

namespace Mottainai.IntegrationTests.Banking;

/// <summary>The unattended-access budget and the per-connection backoff (docs/sync.md).</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class SyncBudgetAndBackoffTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private async Task<(BankingTestHost Host, Family Family, TestBrowser Owner, Guid ConnectionId)> StartAsync()
    {
        var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(owner);
        host.ServeMockAspsp();
        var connectionId = await host.ConnectBankAsync(owner, connector);
        await host.Processor.ProcessDueAsync(Ct);

        return (host, family, owner, connectionId);
    }

    private static async Task<int> UsedAsync(BankingTestHost host, Guid tenantId, Guid connectionId)
    {
        using var tenant = host.Auth.Factory.Services.GetRequiredService<ITenantScopeFactory>().BeginTenantScope(tenantId);
        await using var scope = host.Auth.Factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<UnattendedBudget>().UsedAsync(connectionId, Ct);
    }

    private static async Task SyncAsync(BankingTestHost host, TestBrowser who, Guid connectionId)
    {
        (await who.PostAsync($"/api/bank-connections/{connectionId}/sync")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await host.Processor.ProcessDueAsync(Ct);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AManualRunByTheOwnerWithPsuHeaders_DoesNotSpendTheBudget_ButOneWithoutThemDoes()
    {
        var (host, family, owner, connectionId) = await StartAsync();
        await using var disposable = host;
        // The import the callback queued ran with no PSU context in this test host (no client address), so it is unattended and counts.
        (await UsedAsync(host, family.TenantId, connectionId)).ShouldBe(1);

        owner.ExtraHeaders["X-Azure-ClientIP"] = "203.0.113.7";
        owner.ExtraHeaders["User-Agent"] = "Mozilla/5.0 test";
        await SyncAsync(host, owner, connectionId);

        (await host.Database.ScalarAsync<bool>($"SELECT NOT unattended FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}'")).ShouldBeTrue();
        (await UsedAsync(host, family.TenantId, connectionId)).ShouldBe(1);
        host.Bank.Requests.Where(r => r.Path.EndsWith("/transactions", StringComparison.Ordinal)).Last().Header("psu-ip-address").ShouldBe("203.0.113.7");

        // No address: no PSU context, so the bank is called without a person present and the run counts.
        owner.ExtraHeaders.Clear();
        await SyncAsync(host, owner, connectionId);
        (await UsedAsync(host, family.TenantId, connectionId)).ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFamilyOwnersManualRun_OnSomebodyElsesConnection_SendsNoHeaders_AndCounts()
    {
        var host = await BankingTestHost.CreateAsync(postgres);
        await using var disposable = host;
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var member = await host.SignInAsync(family.MemberUserId, family.TenantId);
        var connector = await host.ActivateConnectorAsync(member);
        host.ServeMockAspsp();
        var connectionId = await host.ConnectBankAsync(member, connector); // the connection belongs to the member
        await host.Processor.ProcessDueAsync(Ct);

        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        owner.ExtraHeaders["X-Azure-ClientIP"] = "198.51.100.9";
        owner.ExtraHeaders["User-Agent"] = "Mozilla/5.0 other";
        await SyncAsync(host, owner, connectionId);

        (await host.Database.ScalarAsync<bool>($"SELECT unattended FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}'")).ShouldBeTrue();
        host.Bank.Requests.Where(r => r.Path.EndsWith("/transactions", StringComparison.Ordinal)).Last().Header("psu-ip-address").ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWaitingScheduledRun_CountsAgainstTheBudget_AndRunsOlderThanADayDoNot()
    {
        var (host, family, _, connectionId) = await StartAsync();
        await using var disposable = host;
        var before = await UsedAsync(host, family.TenantId, connectionId);

        await host.Database.ExecuteAsync($"""
            INSERT INTO sync_runs (id, tenant_id, bank_connection_id, trigger, started_at, status, attempt, tx_new, tx_updated, tx_skipped, tx_reconciled, tx_cancelled, tx_missing, unattended, bank_calls)
            SELECT gen_random_uuid(), tenant_id, id, 'Scheduled', now(), 'Queued', 0, 0, 0, 0, 0, 0, 0, false, 0 FROM bank_connections WHERE id = '{connectionId}'
            """);
        (await UsedAsync(host, family.TenantId, connectionId)).ShouldBe(before + 1);

        await host.Database.ExecuteAsync("UPDATE sync_runs SET started_at = now() - interval '25 hours'");
        (await UsedAsync(host, family.TenantId, connectionId)).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARateLimit_MakesTheConnectionWait_WhatTheBankAsked_AndASuccessClearsIt()
    {
        var (host, family, owner, connectionId) = await StartAsync();
        await using var disposable = host;
        host.ServeMockAspsp(r => r.Path.EndsWith("/details", StringComparison.Ordinal) ? FakeResponse.WithRetryAfter(429, "ASPSP_RATE_LIMIT_EXCEEDED", 7200) : null);

        await SyncAsync(host, owner, connectionId);

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || error_code FROM sync_runs WHERE trigger = 'Manual' AND bank_connection_id = '{connectionId}'")).ShouldBe("Failed/rate-limited");
        (await host.Database.ScalarAsync<int>($"SELECT consecutive_failures FROM bank_connections WHERE id = '{connectionId}'")).ShouldBe(1);
        var waitMinutes = await host.Database.ScalarAsync<double>($"SELECT (extract(epoch FROM next_attempt_at - now()) / 60)::float8 FROM bank_connections WHERE id = '{connectionId}'");
        waitMinutes.ShouldBeInRange(110, 121); // what the bank asked (2 h), not the 30 minutes of the first step
        var shown = (await TestBrowser.ReadJsonAsync(await owner.GetAsync("/api/bank-connections"))).EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == connectionId);
        shown.GetProperty("status").GetString().ShouldBe("RateLimited");
        shown.GetProperty("consecutiveFailures").GetInt32().ShouldBe(1);
        shown.GetProperty("lastErrorCode").GetString().ShouldBe("rate-limited");

        host.ServeMockAspsp();
        await SyncAsync(host, owner, connectionId);

        (await host.Database.ScalarAsync<bool>($"SELECT consecutive_failures = 0 AND next_attempt_at IS NULL AND last_error_code IS NULL FROM bank_connections WHERE id = '{connectionId}'")).ShouldBeTrue();
        (await TestBrowser.ReadJsonAsync(await owner.GetAsync("/api/bank-connections"))).EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == connectionId).GetProperty("status").GetString().ShouldBe("Active");
        family.ShouldNotBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnExpiredSession_ChangesTheStatus_AndIsNotRetried()
    {
        var (host, _, owner, connectionId) = await StartAsync();
        await using var disposable = host;
        host.ServeMockAspsp(r => r.Path.EndsWith("/details", StringComparison.Ordinal) ? FakeResponse.Error(401, "EXPIRED_SESSION") : null);

        await SyncAsync(host, owner, connectionId);

        (await host.Database.ScalarAsync<string>($"SELECT status || '/' || consecutive_failures::text || '/' || (next_attempt_at IS NULL)::text FROM bank_connections WHERE id = '{connectionId}'")).ShouldBe("Expired/0/true");
        (await owner.PostAsync($"/api/bank-connections/{connectionId}/sync")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ThreeFailuresInARow_ShowTheConnectionAsError_ButItStaysUsable()
    {
        var (host, _, owner, connectionId) = await StartAsync();
        await using var disposable = host;
        host.ServeMockAspsp(r => r.Path.EndsWith("/transactions", StringComparison.Ordinal) ? FakeResponse.Error(503, "ASPSP_ERROR") : null);

        for (var i = 0; i < 3; i++)
        {
            await SyncAsync(host, owner, connectionId);
        }

        var shown = (await TestBrowser.ReadJsonAsync(await owner.GetAsync("/api/bank-connections"))).EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == connectionId);
        shown.GetProperty("status").GetString().ShouldBe("Error");
        shown.GetProperty("consecutiveFailures").GetInt32().ShouldBe(3);
        (await owner.PostAsync($"/api/bank-connections/{connectionId}/sync")).StatusCode.ShouldBe(HttpStatusCode.Accepted); // still usable: it can recover
    }
}
