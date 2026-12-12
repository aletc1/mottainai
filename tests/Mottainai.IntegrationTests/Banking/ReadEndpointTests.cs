using System.Globalization;
using System.Net;
using System.Text.Json;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Banking;

[Collection(PostgresCollectionDefinition.Name)]
public class ReadEndpointTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    /// <summary>A family with the Mock ASPSP imported (one account, 55 movements, 3 balances) and a second, unrelated family signed in.</summary>
    private async Task<(BankingTestHost Host, Family Family, TestBrowser Owner, TestBrowser Outsider, Guid Connection, Guid Account)> StartAsync()
    {
        var host = await BankingTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var other = await TenantTestData.CreateFamilyAsync(host.Database, "other");
        var owner = await host.SignInAsync(family.OwnerUserId, family.TenantId);
        var outsider = await host.SignInAsync(other.OwnerUserId, other.TenantId);
        var connector = await host.ActivateConnectorAsync(owner);
        host.ServeMockAspsp();
        var connection = await host.ConnectBankAsync(owner, connector);
        await host.Processor.ProcessDueAsync(Ct);
        var account = await host.Database.ScalarAsync<Guid>($"SELECT bank_account_id FROM bank_connection_accounts WHERE bank_connection_id = '{connection}'");

        return (host, family, owner, outsider, connection, account);
    }

    private static async Task<JsonElement> JsonAsync(TestBrowser browser, string path)
    {
        var response = await browser.GetAsync(path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await TestBrowser.ReadJsonAsync(response);
    }

    private static JsonElement Mine(JsonElement accounts, Guid id) => accounts.EnumerateArray().Single(a => a.GetProperty("id").GetGuid() == id);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAccountsList_ShowsTheLatestBalance_TheConnectionAndTheLastImport()
    {
        var (host, family, owner, outsider, connection, account) = await StartAsync();
        await using var disposable = host;

        var shown = Mine(await JsonAsync(owner, "/api/accounts"), account);

        shown.GetProperty("currency").GetString().ShouldBe("DKK");
        shown.GetProperty("connectionId").GetGuid().ShouldBe(connection);
        shown.GetProperty("bankName").GetString().ShouldBe("Mock ASPSP");
        shown.GetProperty("connectionStatus").GetString().ShouldBe("Active");
        shown.GetProperty("lastImportAt").ValueKind.ShouldNotBe(JsonValueKind.Null);
        shown.GetProperty("ibanMasked").GetString().ShouldNotBeNull().ShouldContain("****"); // masked, never the full IBAN
        shown.GetProperty("balances").GetArrayLength().ShouldBe(3);
        var balance = shown.GetProperty("balance");
        var expected = await host.Database.ScalarAsync<string>($"SELECT amount::text FROM balances WHERE bank_account_id = '{account}' ORDER BY CASE balance_type WHEN 'CLBD' THEN 0 WHEN 'ITBD' THEN 1 WHEN 'ITAV' THEN 2 WHEN 'XPCD' THEN 3 ELSE 4 END, fetched_at DESC LIMIT 1");
        balance.GetProperty("amount").GetDecimal().ShouldBe(decimal.Parse(expected, CultureInfo.InvariantCulture));
        balance.GetProperty("currency").GetString().ShouldBe("DKK");

        // The other family sees none of this family's accounts, but its own fixture ones.
        var theirs = await JsonAsync(outsider, "/api/accounts");
        theirs.EnumerateArray().Any(a => a.GetProperty("id").GetGuid() == account).ShouldBeFalse();
        theirs.EnumerateArray().Any(a => a.GetProperty("id").GetGuid() == family.PersonalAccountId).ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task UpdatingAnAccount_ChangesTheAlias_TheKindAndTheHolders_AndAJointAccountIsHalfAndHalf()
    {
        var (host, family, owner, _, _, account) = await StartAsync();
        await using var disposable = host;

        var update = await owner.PutAsync($"/api/accounts/{account}", new
        {
            alias = "  Conjunta  ",
            kind = "Savings",
            isActive = true,
            holders = new[] { new { userId = family.OwnerUserId, share = 0.5m }, new { userId = family.MemberUserId, share = 0.5m } }
        });
        update.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var shown = Mine(await JsonAsync(owner, "/api/accounts"), account);
        shown.GetProperty("displayName").GetString().ShouldBe("Conjunta");
        shown.GetProperty("kind").GetString().ShouldBe("Savings");
        var holders = shown.GetProperty("holders").EnumerateArray().ToList();
        holders.Count.ShouldBe(2);
        holders.All(h => h.GetProperty("share").GetDecimal() == 0.5m).ShouldBeTrue();
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM audit_log WHERE action = 'account.updated'")).ShouldBe(1);

        // Alone, the person holds it all.
        (await owner.PutAsync($"/api/accounts/{account}", new { alias = (string?)null, kind = "Current", isActive = true, holders = new[] { new { userId = family.MemberUserId, share = 1m } } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var alone = Mine(await JsonAsync(owner, "/api/accounts"), account);
        alone.GetProperty("holders").GetArrayLength().ShouldBe(1);
        alone.GetProperty("holders")[0].GetProperty("userId").GetGuid().ShouldBe(family.MemberUserId);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnInvalidUpdate_IsRejected_AndChangesNothing()
    {
        var (host, family, owner, outsider, _, account) = await StartAsync();
        await using var disposable = host;
        var other = await host.Database.ScalarAsync<Guid>("SELECT user_id FROM tenant_members WHERE tenant_id <> '" + family.TenantId + "' LIMIT 1");

        async Task<JsonElement> Reject(object body)
        {
            var response = await owner.PutAsync($"/api/accounts/{account}", body);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

            return await TestBrowser.ReadJsonAsync(response);
        }

        (await Reject(new { alias = "x", kind = "Current", isActive = true, holders = new[] { new { userId = family.OwnerUserId, share = 0.6m }, new { userId = family.MemberUserId, share = 0.6m } } })).GetProperty("title").GetString().ShouldBe("invalid-holders");
        (await Reject(new { alias = "x", kind = "Current", isActive = true, holders = new[] { new { userId = other, share = 1m } } })).GetProperty("title").GetString().ShouldBe("invalid-holders");
        (await Reject(new { alias = "x", kind = "Spaceship", isActive = true, holders = Array.Empty<object>() })).GetProperty("title").GetString().ShouldBe("invalid-account");
        (await Reject(new { alias = new string('a', 201), kind = "Current", isActive = true, holders = Array.Empty<object>() })).GetProperty("title").GetString().ShouldBe("invalid-account");

        (await host.Database.ScalarAsync<bool>($"SELECT display_name IS NULL FROM bank_accounts WHERE id = '{account}'")).ShouldBeTrue();

        // Another family's account is not found, whatever the body.
        (await outsider.PutAsync($"/api/accounts/{account}", new { alias = "mine", kind = "Current", isActive = false, holders = Array.Empty<object>() })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await host.Database.ScalarAsync<bool>($"SELECT display_name IS NULL AND is_active FROM bank_accounts WHERE id = '{account}'")).ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnInactiveAccount_IsNotImportedByTheNextSync()
    {
        var (host, family, owner, _, connection, account) = await StartAsync();
        await using var disposable = host;
        var before = await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id = '{account}'");

        (await owner.PutAsync($"/api/accounts/{account}", new { alias = (string?)null, kind = "Current", isActive = false, holders = new[] { new { userId = family.OwnerUserId, share = 1m } } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        host.ExtraBookedItems.Add("""{"entry_reference":"AFTER-OFF","transaction_amount":{"currency":"DKK","amount":"1.00"},"credit_debit_indicator":"DBIT","status":"BOOK","booking_date":"2021-09-16","value_date":"2021-09-16","remittance_information":["x"]}""");
        (await owner.PostAsync($"/api/bank-connections/{connection}/sync")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await host.Processor.ProcessDueAsync(Ct);

        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id = '{account}'")).ShouldBe(before);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheMonthlySummary_AddsUpWhatTheDatabaseHolds()
    {
        var (host, _, owner, outsider, _, account) = await StartAsync();
        await using var disposable = host;
        var month = await host.Database.ScalarAsync<string>($"SELECT to_char(booking_date, 'YYYY-MM') FROM transactions WHERE bank_account_id = '{account}' AND status = 'Booked' GROUP BY 1 ORDER BY count(*) DESC, 1 LIMIT 1");
        var scope = $"bank_account_id = '{account}' AND status = 'Booked' AND to_char(booking_date, 'YYYY-MM') = '{month}'";

        var summary = await JsonAsync(owner, $"/api/accounts/{account}/summary?month={month}");

        summary.GetProperty("month").GetString().ShouldBe(month);
        summary.GetProperty("currency").GetString().ShouldBe("DKK");
        summary.GetProperty("bookedCount").GetInt32().ShouldBe((int)await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE {scope}"));
        summary.GetProperty("credits").GetDecimal().ShouldBe(decimal.Parse(await host.Database.ScalarAsync<string>($"SELECT coalesce(sum(amount) FILTER (WHERE amount > 0), 0)::text FROM transactions WHERE {scope}"), CultureInfo.InvariantCulture));
        summary.GetProperty("debits").GetDecimal().ShouldBe(decimal.Parse(await host.Database.ScalarAsync<string>($"SELECT coalesce(sum(amount) FILTER (WHERE amount < 0), 0)::text FROM transactions WHERE {scope}"), CultureInfo.InvariantCulture));
        summary.GetProperty("net").GetDecimal().ShouldBe(summary.GetProperty("credits").GetDecimal() + summary.GetProperty("debits").GetDecimal());
        summary.GetProperty("firstDate").GetString().ShouldBe(await host.Database.ScalarAsync<string>($"SELECT min(booking_date)::text FROM transactions WHERE {scope}"));
        summary.GetProperty("lastDate").GetString().ShouldBe(await host.Database.ScalarAsync<string>($"SELECT max(booking_date)::text FROM transactions WHERE {scope}"));
        var overall = summary.GetProperty("overall");
        overall.GetProperty("bookedCount").GetInt32().ShouldBe(55);
        overall.GetProperty("oldest").GetString().ShouldBe("2021-01-13");
        overall.GetProperty("newest").GetString().ShouldBe("2021-09-14");

        // A month with nothing is empty, not an error.
        var empty = await JsonAsync(owner, $"/api/accounts/{account}/summary?month=1999-01");
        empty.GetProperty("bookedCount").GetInt32().ShouldBe(0);
        empty.GetProperty("firstDate").ValueKind.ShouldBe(JsonValueKind.Null);

        (await owner.GetAsync($"/api/accounts/{account}/summary?month=2021-13")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.GetAsync($"/api/accounts/{account}/summary?month=junk")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await outsider.GetAsync($"/api/accounts/{account}/summary?month={month}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheTransactionsList_IsPagedNewestFirst_AndFiltersBySearchStatusDatesAndHolder()
    {
        var (host, family, owner, outsider, _, account) = await StartAsync();
        await using var disposable = host;
        await owner.PutAsync($"/api/accounts/{account}", new { alias = "Principal", kind = "Current", isActive = true, holders = new[] { new { userId = family.OwnerUserId, share = 1m } } });

        var first = await JsonAsync(owner, $"/api/transactions?accountId={account}&pageSize=20&page=1");
        first.GetProperty("total").GetInt32().ShouldBe(55);
        first.GetProperty("pageSize").GetInt32().ShouldBe(20);
        var items = first.GetProperty("items").EnumerateArray().ToList();
        items.Count.ShouldBe(20);
        var dates = items.Select(i => i.GetProperty("bookingDate").GetString()!).ToList();
        dates.ShouldBe(dates.OrderByDescending(d => d, StringComparer.Ordinal).ToList());
        items.All(i => i.GetProperty("currency").GetString() == "DKK" && i.GetProperty("accountName").GetString() == "Principal").ShouldBeTrue();
        items[0].TryGetProperty("raw", out _).ShouldBeFalse();

        var last = await JsonAsync(owner, $"/api/transactions?accountId={account}&pageSize=20&page=3");
        last.GetProperty("items").GetArrayLength().ShouldBe(15);

        // Every row shows once across the pages.
        var ids = new HashSet<Guid>();
        foreach (var page in new[] { 1, 2, 3 })
        {
            foreach (var item in (await JsonAsync(owner, $"/api/transactions?accountId={account}&pageSize=20&page={page}")).GetProperty("items").EnumerateArray())
            {
                ids.Add(item.GetProperty("id").GetGuid()).ShouldBeTrue();
            }
        }

        ids.Count.ShouldBe(55);

        // Dates are inclusive.
        var range = await JsonAsync(owner, $"/api/transactions?accountId={account}&from=2021-03-01&to=2021-03-31&pageSize=200");
        range.GetProperty("total").GetInt32().ShouldBe((int)await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id = '{account}' AND booking_date BETWEEN '2021-03-01' AND '2021-03-31'"));

        // Search is case-insensitive, on the description and on the counterparty.
        var word = await host.Database.ScalarAsync<string>($"SELECT split_part(description, ' ', 1) FROM transactions WHERE bank_account_id = '{account}' AND description IS NOT NULL AND length(split_part(description, ' ', 1)) > 3 LIMIT 1");
        var found = await JsonAsync(owner, $"/api/transactions?accountId={account}&q={Uri.EscapeDataString(word.ToUpperInvariant())}&pageSize=200");
        found.GetProperty("total").GetInt32().ShouldBe((int)await host.Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id = '{account}' AND (lower(description) LIKE '%' || lower('{word.Replace("'", "''", StringComparison.Ordinal)}') || '%' OR lower(counterparty_name) LIKE '%' || lower('{word.Replace("'", "''", StringComparison.Ordinal)}') || '%')"));
        found.GetProperty("total").GetInt32().ShouldBeGreaterThan(0);
        (await JsonAsync(owner, $"/api/transactions?accountId={account}&q=zzz-no-such-thing")).GetProperty("total").GetInt32().ShouldBe(0);

        // Status and holder.
        (await JsonAsync(owner, $"/api/transactions?accountId={account}&status=Pending")).GetProperty("total").GetInt32().ShouldBe(0);
        (await JsonAsync(owner, $"/api/transactions?accountId={account}&status=Booked")).GetProperty("total").GetInt32().ShouldBe(55);
        (await JsonAsync(owner, $"/api/transactions?accountId={account}&holderId={family.OwnerUserId}")).GetProperty("total").GetInt32().ShouldBe(55);
        (await JsonAsync(owner, $"/api/transactions?accountId={account}&holderId={family.MemberUserId}")).GetProperty("total").GetInt32().ShouldBe(0);

        // Bad input is a 400; a page size past the maximum is clamped.
        (await owner.GetAsync("/api/transactions?status=nonsense")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.GetAsync("/api/transactions?from=2021-05-01&to=2021-04-01")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.GetAsync($"/api/transactions?q={new string('a', 101)}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(owner, $"/api/transactions?accountId={account}&pageSize=100000")).GetProperty("pageSize").GetInt32().ShouldBe(200);
        (await JsonAsync(owner, $"/api/transactions?accountId={account}&page=2147483647&pageSize=200")).GetProperty("items").GetArrayLength().ShouldBe(0);

        // Another family sees nothing of it, even asking for the account by id.
        (await JsonAsync(outsider, $"/api/transactions?accountId={account}")).GetProperty("total").GetInt32().ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ATransactionsDetail_HasTheMappedFields_NeverTheRawPayload_AndIsInvisibleToOtherFamilies()
    {
        var (host, _, owner, outsider, _, account) = await StartAsync();
        await using var disposable = host;
        var id = await host.Database.ScalarAsync<Guid>($"SELECT id FROM transactions WHERE bank_account_id = '{account}' AND entry_reference IS NOT NULL ORDER BY booking_date DESC LIMIT 1");

        var response = await owner.GetAsync($"/api/transactions/{id}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var detail = JsonDocument.Parse(text).RootElement;

        var transaction = detail.GetProperty("transaction");
        transaction.GetProperty("id").GetGuid().ShouldBe(id);
        transaction.GetProperty("currency").GetString().ShouldBe("DKK");
        transaction.GetProperty("status").GetString().ShouldBe("Booked");
        detail.GetProperty("entryReference").GetString().ShouldNotBeNullOrEmpty();
        detail.GetProperty("movementType").GetString().ShouldNotBeNullOrEmpty();
        detail.GetProperty("importedAt").ValueKind.ShouldNotBe(JsonValueKind.Null);
        text.ShouldNotContain("raw", Case.Insensitive);

        // The sign follows the database (debits negative).
        var stored = await host.Database.ScalarAsync<string>($"SELECT amount::text FROM transactions WHERE id = '{id}'");
        transaction.GetProperty("amount").GetDecimal().ShouldBe(decimal.Parse(stored, CultureInfo.InvariantCulture));

        (await outsider.GetAsync($"/api/transactions/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await owner.GetAsync($"/api/transactions/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryReadEndpoint_NeedsASession()
    {
        var (host, _, _, _, _, account) = await StartAsync();
        await using var disposable = host;
        var anonymous = host.Auth.NewBrowser();

        foreach (var path in new[] { "/api/accounts", $"/api/accounts/{account}/summary", "/api/transactions", $"/api/transactions/{Guid.NewGuid()}" })
        {
            (await anonymous.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
    }
}
