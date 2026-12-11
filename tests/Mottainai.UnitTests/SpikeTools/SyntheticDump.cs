using System.Globalization;
using System.Text.Json.Nodes;
using Mottainai.SpikeTools;

namespace Mottainai.UnitTests.SpikeTools;

/// <summary>A made-up dump with every kind of sensitive value the tools must handle. Nothing here is real data.</summary>
internal static class SyntheticDump
{
    public const string OwnIban = "ES9121000418450200051332";
    public const string OtherOwnIban = "ES7921000813610123456789";
    public const string ThirdPartyIban = "DE89370400440532013000";
    public const string HolderName = "JOSE PEREZ GARCIA";
    public const string FriendName = "MARIA LOPEZ RUIZ";
    public const string CardNumber = "4539148803436467";
    public const string Phone = "600123456";
    public const string LandlordName = "CARLOS SANZ MORA";

    public static SessionDump Create(string bank = "Fake Bank")
    {
        var transactions = new JsonArray();
        for (var i = 0; i < 12; i++)
        {
            transactions.Add(Transaction($"CARD{i}", $"COMPRA TARJ. {CardNumber[..^1]}{i % 10} MERCADONA MADRID", "DBIT", $"2026-03-{10 + i}", "23.45", mcc: "5411", code: "CARD", balance: (976.55m - i).ToString("0.00", CultureInfo.InvariantCulture)));
        }

        for (var i = 0; i < 4; i++)
        {
            transactions.Add(Transaction($"BIZ{i}", $"BIZUM A FAVOR DE {FriendName} CONCEPTO CENA CON {Phone}", "DBIT", $"2026-02-{10 + i}", "12.00", creditor: FriendName, creditorIban: ThirdPartyIban, code: "BIZUM"));
        }

        for (var i = 0; i < 3; i++)
        {
            transactions.Add(Transaction($"OWN{i}", "TRASPASO ENTRE CUENTAS", "DBIT", $"2026-01-{10 + i}", "500.00", creditor: HolderName, creditorIban: OtherOwnIban, code: "TRF"));
        }

        for (var i = 0; i < 5; i++)
        {
            transactions.Add(Transaction($"DD{i}", "RECIBO IBERDROLA CLIENTES SA", "DBIT", $"2025-12-{10 + i}", "61.90", creditor: "IBERDROLA CLIENTES SAU", creditorIban: "ES0000000000000000000000", code: "SEPA"));
        }

        transactions.Add(Transaction("ONE", "COMPRA TARJ. PANADERIA SECRETA", "DBIT", "2025-11-01", "3.00", creditor: "PANADERIA SECRETA", code: "CARD2"));
        for (var i = 0; i < 3; i++)
        {
            transactions.Add(Transaction($"TRF{i}", "TRANSF. A FAVOR DE ANA GIL SOLER", "DBIT", $"2026-01-2{i}", "50.00", creditor: "ANA GIL SOLER", creditorIban: ThirdPartyIban, code: "TRF2", description: "TRANSF. DE ANA GIL SOLER"));
        }

        transactions.Add(Transaction("OTHER1", "PAGO ALQUILER", "DBIT", "2026-03-22", "700.00", creditor: LandlordName, code: "OTHER", status: "PDNG", balance: "123.45"));
        transactions.Add(Transaction("PEND", "COMPRA TARJ. MERCADONA MADRID", "DBIT", "2026-03-20", "9.99", code: "CARD", status: "PDNG"));

        var details = JsonNode.Parse($$"""
            {"name":"{{HolderName}}","details":"Cuenta nomina","cash_account_type":"CACC","product":"Cuenta","currency":"EUR","credit_limit":{"currency":"EUR","amount":"2000.00"},
             "account_id":{"iban":"{{OwnIban}}"},"all_account_ids":[{"iban":"{{OwnIban}}"}],
             "postal_address":{"address_line":["CALLE FALSA 1"],"country":"ES"},"uid":"11111111-2222-3333-4444-555555555555"}
            """)!;
        var otherDetails = JsonNode.Parse($$$"""{"name":"{{{HolderName}}}","cash_account_type":"CARD","account_id":{"iban":"{{{OtherOwnIban}}}"}}""")!;
        var balances = JsonNode.Parse("""{"balances":[{"name":"Closing booked","balance_amount":{"currency":"EUR","amount":"1000.00"},"balance_type":"CLBD"}]}""")!;
        var session = JsonNode.Parse($$"""
            {"session_id":"sess-abc-123","psu_type":"personal","access":{"valid_until":"2027-03-10T00:00:00Z"},
             "accounts":[{"uid":"11111111-2222-3333-4444-555555555555","name":"{{HolderName}}","cash_account_type":"CACC","account_id":{"iban":"{{OwnIban}}"},"identification_hash":"abcdef0123456789"}]}
            """)!;

        var main = transactions.Where(t => (string?)t!["status"] == "BOOK").Select(t => t!.DeepClone()).ToList();
        var pending = transactions.Where(t => (string?)t!["status"] == "PDNG").Select(t => t!.DeepClone()).ToList();

        return new SessionDump("app", bank, "/tmp/session", "/tmp/session/dump-20261211-120000", session,
            [new AccountDump("acc01", details, balances, main, pending, 1, 1), new AccountDump("acc02", otherDetails, null, [], [], 0, 0)],
            JsonNode.Parse("""[{"Account":"acc01","Call":"details","Page":0,"HttpStatus":200,"ErrorCode":null},{"Account":"acc01","Call":"balances","Page":0,"HttpStatus":422,"ErrorCode":"PSU_HEADER_INVALID"}]""")!.AsArray());
    }

    private static JsonObject Transaction(
        string reference, string remittance, string direction, string date, string amount,
        string? mcc = null, string? creditor = null, string? creditorIban = null, string? code = null, string status = "BOOK", string? balance = null, string? description = null)
    {
        var transaction = new JsonObject
        {
            ["entry_reference"] = reference + "000",
            ["transaction_amount"] = new JsonObject { ["currency"] = "EUR", ["amount"] = amount },
            ["credit_debit_indicator"] = direction,
            ["status"] = status,
            ["booking_date"] = date,
            ["remittance_information"] = new JsonArray(remittance),
            ["bank_transaction_code"] = new JsonObject { ["code"] = code, ["description"] = description ?? "Operacion " + code },
        };
        if (mcc is not null)
        {
            transaction["merchant_category_code"] = mcc;
        }

        if (creditor is not null)
        {
            transaction["creditor"] = new JsonObject { ["name"] = creditor, ["postal_address"] = new JsonObject { ["town_name"] = "SECRET TOWN" } };
        }

        if (creditorIban is not null)
        {
            transaction["creditor_account"] = new JsonObject { ["iban"] = creditorIban };
        }

        if (balance is not null)
        {
            transaction["balance_after_transaction"] = new JsonObject { ["currency"] = "EUR", ["amount"] = balance };
        }

        return transaction;
    }
}
