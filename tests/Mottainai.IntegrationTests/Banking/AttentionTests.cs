using System.Net;
using System.Text.Json;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Banking;

/// <summary>What needs a person (<c>/api/attention</c>) and how superseded, cancelled and missing movements show in the lists and the summary (docs/decisions/0010-pending-in-totals.md).</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class AttentionTests(PostgresFixture postgres)
{
    private static async Task<Guid> AddConnectionAsync(BankingTestHost host, Family family, string bank, string set)
    {
        var id = await host.Database.ScalarAsync<Guid>($"""
            INSERT INTO bank_connections (id, tenant_id, eb_application_id, owner_user_id, aspsp_name, aspsp_country, status, created_at, consecutive_failures)
            SELECT gen_random_uuid(), tenant_id, eb_application_id, owner_user_id, '{bank}', 'ES', 'Active', now(), 0 FROM bank_connections WHERE id = '{family.BankConnectionId}'
            RETURNING id
            """);
        await host.Database.ExecuteAsync($"UPDATE bank_connections SET {set} WHERE id = '{id}'");

        return id;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAttentionList_HasWhatNeedsAPerson_WithSeverity_AndCodesOnly_ForAnyMember_AndNothingOfAnotherFamily()
    {
        var host = await BankingTestHost.CreateAsync(postgres);
        await using var disposable = host;
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var other = await TenantTestData.CreateFamilyAsync(host.Database, "other");
        await host.Database.ExecuteAsync($"UPDATE bank_connections SET status = 'Revoked' WHERE id IN ('{family.BankConnectionId}', '{other.BankConnectionId}')"); // the fixtures' own connections: revoked on purpose, so they need nothing

        var soon = await AddConnectionAsync(host, family, "Soon Bank", "valid_until = now() + interval '2 days'");
        var later = await AddConnectionAsync(host, family, "Later Bank", "valid_until = now() + interval '10 days'");
        var expired = await AddConnectionAsync(host, family, "Expired Bank", "valid_until = now() - interval '1 day'");
        var failing = await AddConnectionAsync(host, family, "Failing Bank", "consecutive_failures = 3, last_error_code = 'bank-unavailable'");
        var bankRevoked = await AddConnectionAsync(host, family, "Revoked Bank", "status = 'Revoked', last_error_code = 'session-revoked'");
        await AddConnectionAsync(host, family, "Fine Bank", "valid_until = now() + interval '90 days'");
        await AddConnectionAsync(host, other, "Other Bank", "valid_until = now() + interval '1 day'");
        await host.Database.ExecuteAsync($"UPDATE transactions SET missing_from_source_at = now() WHERE id = '{family.TransactionId}'");

        var member = await host.SignInAsync(family.MemberUserId, family.TenantId); // not an Owner: everyone sees the family's attention list
        var response = await member.GetAsync("/api/attention");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var items = (await TestBrowser.ReadJsonAsync(response)).EnumerateArray().ToList();

        string Describe(JsonElement i) => $"{i.GetProperty("kind").GetString()}/{i.GetProperty("severity").GetString()}/{(i.GetProperty("connectionId").ValueKind == JsonValueKind.Null ? "-" : i.GetProperty("aspspName").GetString())}";
        items.Select(Describe).Order().ShouldBe(
            ["expiring/urgent/Soon Bank", "expiring/warning/Later Bank", "failing/urgent/Failing Bank", "reconnect/urgent/Expired Bank", "reconnect/urgent/Revoked Bank", "review/warning/-"]);
        items.Single(i => i.GetProperty("connectionId").ValueKind != JsonValueKind.Null && i.GetProperty("aspspName").GetString() == "Soon Bank").GetProperty("daysLeft").GetInt32().ShouldBe(2);
        items.Single(i => i.GetProperty("kind").GetString() == "failing").GetProperty("code").GetString().ShouldBe("bank-unavailable");
        items.Single(i => i.GetProperty("kind").GetString() == "failing").GetProperty("count").GetInt32().ShouldBe(3);
        items.Single(i => i.GetProperty("kind").GetString() == "review").GetProperty("count").GetInt32().ShouldBe(1);
        new[] { soon, later, expired, failing, bankRevoked }.ShouldAllBe(id => items.Any(i => i.GetProperty("connectionId").ValueKind != JsonValueKind.Null && i.GetProperty("connectionId").GetGuid() == id));

        // The other family sees only its own.
        var outsider = await host.SignInAsync(other.OwnerUserId, other.TenantId);
        var theirs = (await TestBrowser.ReadJsonAsync(await outsider.GetAsync("/api/attention"))).EnumerateArray().ToList();
        theirs.Select(Describe).ShouldBe(["expiring/urgent/Other Bank"]);

        // No session, no list.
        (await host.Auth.NewBrowser().GetAsync("/api/attention")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SupersededAndCancelledMovements_AreHiddenFromTheDefaultList_ButAskedForByStatus_AndAreNeverCounted()
    {
        var host = await BankingTestHost.CreateAsync(postgres);
        await using var disposable = host;
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        await host.Database.ExecuteAsync($"DELETE FROM transactions WHERE tenant_id = '{family.TenantId}' AND id <> '{family.TransactionId}'");
        const string emptyJson = "{}";
        // Four more rows on the fixture's account: pending, superseded, cancelled and a booked one the bank stopped returning.
        foreach (var (status, amount, flagged, day) in new[] { ("Pending", -10m, false, 3), ("Superseded", -20m, false, 4), ("Cancelled", -30m, false, 5), ("Booked", -40m, true, 6) })
        {
            await host.Database.ExecuteAsync($"""
                INSERT INTO transactions (id, tenant_id, bank_account_id, source, content_hash, occurrence, status, booking_date, amount, currency, raw, movement_type, created_at, updated_at, missing_from_source_at)
                SELECT gen_random_uuid(), tenant_id, bank_account_id, 'EnableBanking', repeat('a', 64), {day}, '{status}', current_date, {amount.ToString(System.Globalization.CultureInfo.InvariantCulture)}, currency, '{emptyJson}'::jsonb, 'Expense', now(), now(), {(flagged ? "now()" : "NULL")}
                FROM transactions WHERE id = '{family.TransactionId}'
                """);
        }

        var all = (await TestBrowser.ReadJsonAsync(await owner.GetAsync("/api/transactions?pageSize=200"))).GetProperty("items").EnumerateArray().ToList();
        all.Select(i => i.GetProperty("status").GetString()).Order().ShouldBe(["Booked", "Booked", "Pending"]);
        all.Single(i => i.GetProperty("missingFromSource").GetBoolean()).GetProperty("amount").GetDecimal().ShouldBe(-40m);

        async Task<List<string?>> StatusesAsync(string query) => (await TestBrowser.ReadJsonAsync(await owner.GetAsync($"/api/transactions?pageSize=200&{query}"))).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("status").GetString()).ToList();
        (await StatusesAsync("status=Superseded")).ShouldBe(["Superseded"]);
        (await StatusesAsync("status=Cancelled")).ShouldBe(["Cancelled"]);
        (await StatusesAsync("flag=missing")).ShouldBe(["Booked"]);
        (await owner.GetAsync("/api/transactions?flag=nonsense")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // The month summary counts booked rows only; the pending ones are added up apart; superseded and cancelled are in neither.
        var account = family.PersonalAccountId;
        var summary = await TestBrowser.ReadJsonAsync(await owner.GetAsync($"/api/accounts/{account}/summary"));
        summary.GetProperty("pendingCount").GetInt32().ShouldBe(1);
        summary.GetProperty("pendingNet").GetDecimal().ShouldBe(-10m);
        summary.GetProperty("debits").GetDecimal().ShouldBe(-40m + await FixtureBookedDebitThisMonthAsync(host, family));
    }

    private static async Task<decimal> FixtureBookedDebitThisMonthAsync(BankingTestHost host, Family family)
    {
        var text = await host.Database.ScalarAsync<string>($"SELECT coalesce(sum(amount), 0)::text FROM transactions WHERE id = '{family.TransactionId}' AND amount < 0 AND booking_date >= date_trunc('month', current_date)");

        return decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
    }
}
