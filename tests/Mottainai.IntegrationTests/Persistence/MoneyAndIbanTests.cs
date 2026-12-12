using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Infrastructure.Security;
using Npgsql;

namespace Mottainai.IntegrationTests.Persistence;

[Collection(PostgresCollectionDefinition.Name)]
public class MoneyAndIbanTests(PostgresFixture postgres) : TwoFamiliesTestBase(postgres)
{
    // The documentation example, not a real account.
    private const string FullIban = "ES9121000418450200051332";
    private const string FullIbanSpaced = "ES91 2100 0418 4502 0005 1332";

    private static readonly HmacIbanHasher Hasher =
        new(Options.Create(new IbanHashOptions { HmacKey = MottainaiWebApplicationFactory.TestIbanHmacKey }));

    [Theory]
    [InlineData("0.01")]
    [InlineData("-0.01")]
    [InlineData("1234.50")]
    [InlineData("-12345.67")]
    [InlineData("9999999999999999.99")]
    [InlineData("-9999999999999999.99")]
    [Trait("Category", "Integration")]
    public async Task Money_RoundTripsExactly(string text)
    {
        var amount = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        var reference = $"money-{text}";

        using (Database.AsTenant(A.TenantId))
        {
            await using var db = Database.NewContext();
            db.Transactions.Add(TenantTestData.NewTransaction(A.PersonalAccountId, reference, amount, new DateOnly(2026, 11, 5)));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using (Database.AsTenant(A.TenantId))
        {
            await using var db = Database.NewContext();
            var saved = await db.Transactions.SingleAsync(t => t.EntryReference == reference, TestContext.Current.CancellationToken);

            saved.Amount.Amount.ShouldBe(amount);
            saved.Amount.Currency.Code.ShouldBe("EUR");
        }

        // The database text is exactly what was sent: no floating-point noise.
        var stored = await Database.ScalarAsync<string>($"SELECT amount::text FROM transactions WHERE entry_reference = '{reference}'");
        stored.ShouldBe(text);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MoneyColumns_AreNumeric18_2_AndCurrencyIsChar3()
    {
        foreach (var table in new[] { "transactions", "balances" })
        {
            (await Database.ScalarAsync<string>($"SELECT data_type || ':' || numeric_precision || ':' || numeric_scale FROM information_schema.columns WHERE table_name = '{table}' AND column_name = 'amount'"))
                .ShouldBe("numeric:18:2");
            (await Database.ScalarAsync<string>($"SELECT data_type || ':' || character_maximum_length FROM information_schema.columns WHERE table_name = '{table}' AND column_name = 'currency'"))
                .ShouldBe("character:3");
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task NoFloatingPointColumnExists()
    {
        (await Database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema = 'public' AND data_type IN ('real', 'double precision')"))
            .ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void IbanHash_IsDeterministic_DependsOnTheKey_AndIgnoresFormatting()
    {
        Hasher.Hash(FullIban).ShouldBe(Hasher.Hash(FullIbanSpaced));
        Hasher.Hash(FullIban).ShouldBe(Hasher.Hash(FullIban.ToLowerInvariant()));

        var otherKey = new HmacIbanHasher(Options.Create(new IbanHashOptions { HmacKey = Convert.ToBase64String(new byte[32].Select((_, i) => (byte)(i + 99)).ToArray()) }));
        otherKey.Hash(FullIban).ShouldNotBe(Hasher.Hash(FullIban));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheFullIban_IsNeverPersisted_InAnyColumnOfAnyTable()
    {
        Guid accountId;
        using (Database.AsTenant(A.TenantId))
        {
            await using var db = Database.NewContext();
            var account = TenantTestData.NewAccount(A.BankConnectionId, "hash-with-iban", FullIban, Hasher.Hash(FullIban));
            db.BankAccounts.Add(account);
            accountId = account.Id;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);

            var transaction = TenantTestData.NewTransaction(account.Id, "iban-tx", -10m, new DateOnly(2026, 11, 6));
            transaction.CounterpartyIbanHash = Hasher.Hash(FullIban);
            transaction.Description = RawPayloadSanitizer.MaskIbansInText($"Traspaso a {FullIbanSpaced} gracias");
            transaction.Raw = RawPayloadSanitizer.Sanitise($$"""{"creditor_account":{"iban":"{{FullIban}}"},"remittance_information":["Traspaso a {{FullIbanSpaced}} gracias"],"all_account_ids":[{"identification":"{{FullIban}}","scheme_name":"IBAN"}]}""");
            db.Transactions.Add(transaction);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        var dump = new System.Text.StringBuilder();
        foreach (var table in await TablesAsync(connection))
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT coalesce(string_agg(t::text, E'\\n'), '') FROM \"{table}\" t";
            dump.AppendLine((string)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!);
        }

        var everything = dump.ToString();
        everything.ShouldContain("ES91 **** **** **** 1332", customMessage: "the masked form is what is stored");
        everything.ShouldNotContain(FullIban);
        everything.ShouldNotContain(FullIbanSpaced);
        everything.ShouldNotContain("21000418450200051332");
        everything.ShouldNotContain("2100 0418");

        // The hash is what matches accounts: it round-trips and finds the account.
        using var scope = Database.AsTenant(A.TenantId);
        await using var db2 = Database.NewContext();
        var hash = Hasher.Hash(FullIbanSpaced);
        (await db2.BankAccounts.SingleAsync(a => a.IbanHash == hash, TestContext.Current.CancellationToken)).Id.ShouldBe(accountId);
    }

    private static async Task<List<string>> TablesAsync(NpgsqlConnection connection)
    {
        var tables = new List<string>();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE'";
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }
}
