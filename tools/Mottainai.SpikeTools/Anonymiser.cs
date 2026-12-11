using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mottainai.SpikeTools;

/// <summary>
/// Turns a raw dump into fixtures that are safe to commit: IBANs, card numbers, ids, emails, DNI/NIE and names become
/// consistent fakes; merchants, dates, codes, structure and amount signs are kept; amounts are perturbed by up to 15 %.
/// Balances are recomputed so the sample's running balance stays consistent.
/// </summary>
public sealed partial class Anonymiser(PrivateTerms terms, IReadOnlySet<string> ownIbans)
{
    private const int SamplePerGroup = 3;
    private const int MaxPerAccount = 60;

    /// <summary>A counterparty name is kept only if it appears in at least this many transactions (a recurring business, not a person).</summary>
    private const int MinimumNameCount = 3;
    private const int PageSize = 10;
    private const string FreeText = "CONCEPTO DE PRUEBA";

    private static readonly string[] IdKeys =
        ["uid", "session_id", "identification_hash", "identification_hashes", "entry_reference", "transaction_id", "authorization_id", "psu_id_hash", "reference_number"];

    // Structural values that carry no personal data and must keep their exact shape (dates, codes, statuses, amounts).
    private static readonly string[] SafeKeys =
    [
        "amount", "booking_date", "value_date", "transaction_date", "reference_date", "last_change_date_time", "valid_until", "authorized",
        "created", "currency", "status", "credit_debit_indicator", "balance_type", "code", "sub_code", "merchant_category_code",
        "cash_account_type", "psu_type", "continuation_key", "country", "usage", "product",
    ];

    private static readonly string[] PartyKeys = ["creditor", "debtor"];


    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private readonly Pseudonymiser _pseudo = new(terms.Salt);
    private readonly Dictionary<string, string> _ibans = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _people = new(StringComparer.Ordinal);
    private Dictionary<string, int> _nameFrequency = new(StringComparer.Ordinal);
    private int _emails;
    private int _businesses;

    /// <summary>Counterparty names that were replaced, so the self-check can prove none of them survived.</summary>
    public HashSet<string> MaskedNames { get; } = new(StringComparer.Ordinal);

    // The paths below come from the developer's own command-line arguments (checked to be under tests/fixtures) and from
    // folder names inside their own dump: a local tool, not an exposed input, so path-traversal findings do not apply.
    /// <summary>Writes the fixtures of one session dump under <paramref name="outDirectory"/>.</summary>
    public void Write(SessionDump dump, string outDirectory)
    {
        Directory.CreateDirectory(outDirectory);
        _nameFrequency = dump.Accounts.SelectMany(a => a.Main.Concat(a.Pending))
            .SelectMany(t => PartyKeys.Select(k => (string?)t[k]?["name"]).OfType<string>().Distinct(StringComparer.Ordinal))
            .GroupBy(TextNormaliser.Normalise, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var session = dump.Session.DeepClone();
        foreach (var sessionAccount in session["accounts"]?.AsArray() ?? [])
        {
            // Session accounts repeat the holder name, address and credit limit of the account details.
            StripHolder(sessionAccount!);
            PerturbMoney(sessionAccount, Factor("session"));
        }

        File.WriteAllText(Path.Combine(outDirectory, "session.json"), Serialise(Sanitise(session, null)));  // nosemgrep: csharp.lang.security.filesystem.unsafe-path-combine.unsafe-path-combine

        foreach (var account in dump.Accounts)
        {
            var directory = Path.Combine(outDirectory, account.Label);
            Directory.CreateDirectory(directory);
            var factor = Factor(account.Label);

            if (account.Details is not null)
            {
                var details = StripHolder(account.Details.DeepClone());
                PerturbMoney(details, factor);
                File.WriteAllText(Path.Combine(directory, "details.json"), Serialise(Sanitise(details, null)));  // nosemgrep: csharp.lang.security.filesystem.unsafe-path-combine.unsafe-path-combine
            }

            var balances = account.Balances?.DeepClone();
            if (balances is not null)
            {
                PerturbMoney(balances, factor);
                File.WriteAllText(Path.Combine(directory, "balances.json"), Serialise(Sanitise(balances, null)));  // nosemgrep: csharp.lang.security.filesystem.unsafe-path-combine.unsafe-path-combine
            }

            var sample = Sample(account);
            var transactions = sample.Select(t => AnonymiseTransaction(t)).ToList();
            RecomputeBalances(transactions, balances);
            WritePages(directory, transactions);
        }
    }

    private static string Serialise(JsonNode? node) => node?.ToJsonString(Indented) ?? "null";

    private static JsonObject StripHolder(JsonNode details)
    {
        var root = details.AsObject();
        // The account name and details are the holder's name or a nickname: never keep them.
        if (root.ContainsKey("name"))
        {
            root["name"] = "CUENTA DE PRUEBA";
        }

        if (root.ContainsKey("details"))
        {
            root["details"] = "DETALLE DE CUENTA DE PRUEBA";
        }

        root.Remove("postal_address");

        return root;
    }

    /// <summary>A few transactions of every (bank code, kind) group so every shape is represented, plus pending items.</summary>
    private List<JsonNode> Sample(AccountDump account)
    {
        var picked = account.Main.Concat(account.Pending)
            .GroupBy(t => $"{t["bank_transaction_code"]?["code"]}/{t["bank_transaction_code"]?["sub_code"]}/{TransactionClassifier.Classify(t, ownIbans)}/{t["status"]}")
            .SelectMany(g => g.Take(SamplePerGroup))
            .OrderByDescending(t => (string?)t["booking_date"] ?? (string?)t["value_date"] ?? (string?)t["transaction_date"] ?? "")
            .Take(MaxPerAccount)
            .Select(t => t.DeepClone())
            .ToList();

        return picked;
    }

    private JsonNode AnonymiseTransaction(JsonNode transaction)
    {
        var kind = TransactionClassifier.Classify(transaction, ownIbans);
        var freeText = kind is TransactionClass.Bizum or TransactionClass.Transfer or TransactionClass.OwnTransfer;
        var root = transaction.AsObject();
        var reference = (string?)root["entry_reference"] ?? (string?)root["transaction_id"] ?? root.ToJsonString();

        // Deny by default: a counterparty name survives only for card purchases and direct debits, and only when it recurs.
        // Everything else (Bizum, transfers, one-off payees) becomes a fake, and the same name is removed from the text.
        var masked = new List<(string Real, string Fake)>();
        foreach (var party in PartyKeys)
        {
            if (root[party]?["name"] is JsonNode nameNode)
            {
                var real = (string)nameNode!;
                var keep = kind is TransactionClass.CardPurchase or TransactionClass.SepaDebit
                    && _nameFrequency.GetValueOrDefault(TextNormaliser.Normalise(real)) >= MinimumNameCount;
                if (!keep)
                {
                    var fake = freeText ? Person(real) : Business(real);
                    root[party]!["name"] = fake;
                    MaskedNames.Add(real);
                    masked.Add((real, fake));
                }
            }

            root[party]?.AsObject().Remove("postal_address");
        }

        if (root["remittance_information"] is JsonArray remittance)
        {
            root["remittance_information"] = new JsonArray(remittance
                .Select(item => (JsonNode?)JsonValue.Create(MaskNames(RemittanceLine(item?.GetValue<string>() ?? "", freeText), masked)))
                .ToArray());
        }

        // The bank's own description of the code is text too: some banks put the concept or the counterparty in it.
        if (root["bank_transaction_code"]?["description"]?.GetValue<string>() is { } description)
        {
            root["bank_transaction_code"]!["description"] = MaskNames(RemittanceLine(description, freeText), masked);
        }

        // Every amount in the transaction (not just transaction_amount) moves by the same per-transaction factor.
        PerturbMoney(root, Factor(reference));

        return Sanitise(root, null)!;
    }

    private string RemittanceLine(string line, bool freeText)
    {
        if (freeText)
        {
            var normalised = TextNormaliser.Normalise(line);
            foreach (var keyword in RemittanceTemplater.FreeTextKeywords)
            {
                var index = normalised.IndexOf(keyword, StringComparison.Ordinal);
                if (index >= 0)
                {
                    var end = RemittanceTemplater.EndOfWord(normalised, index);

                    return normalised.Length > end ? $"{normalised[..end]} {FreeText}" : normalised;
                }
            }

            return FreeText;
        }

        return SanitiseText(line);
    }

    /// <summary>Walks the tree replacing identifiers by key and scrubbing every remaining string.</summary>
    private JsonNode? Sanitise(JsonNode? node, string? key)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var property in obj.ToList())
                {
                    // Containers are sanitised in place; assigning one back to its own parent would throw.
                    var result = Sanitise(property.Value, property.Key);
                    if (!ReferenceEquals(result, property.Value))
                    {
                        obj[property.Key] = result;
                    }
                }

                return obj;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    var result = Sanitise(array[i], key);
                    if (!ReferenceEquals(result, array[i]))
                    {
                        array[i] = result;
                    }
                }

                return array;
            case JsonValue value when value.TryGetValue<string>(out var text):
                if (key is not null && SafeKeys.Contains(key, StringComparer.Ordinal))
                {
                    return node;
                }

                if (key is not null && IdKeys.Contains(key, StringComparer.Ordinal))
                {
                    return _pseudo.Map(text);
                }

                return key == "identification" ? _pseudo.Map(text) : SanitiseText(text);
            default:
                return node;
        }
    }

    private string SanitiseText(string text)
    {
        text = EmailPattern().Replace(text, _ => $"user{++_emails}@example.invalid");
        text = DniPattern().Replace(text, m => FakeDni(m.Value));

        // One pass over IBANs and digit runs: otherwise the digits of a freshly made fake IBAN would be mangled as a run.
        text = IbanOrDigitRun().Replace(text, m =>
        {
            if (m.Groups["iban"].Success)
            {
                return Iban.LooksLikeIban(m.Value) && !Iban.IsFake(m.Value) ? FakeIban(m.Value) : m.Value;
            }

            return m.Value.Count(char.IsAsciiDigit) >= 8 && !DatePattern().IsMatch(m.Value) ? _pseudo.MapDigitRun(m.Value) : m.Value;
        });

        foreach (var name in terms.OwnNames)
        {
            text = ReplaceIgnoringCaseAndAccents(text, name, "TITULAR DE PRUEBA");
        }

        return text;
    }

    private string FakeIban(string real)
    {
        if (!_ibans.TryGetValue(real, out var fake))
        {
            fake = Iban.MakeFake(real[..2], real.Length, _ibans.Count + 1);
            _ibans[real] = fake;
        }

        return fake;
    }

    private string FakeDni(string real)
    {
        var letters = "TRWAGMYFPDXBNJZSQVHLCKE";
        var digits = _pseudo.Index(real, 10000).ToString("0000", CultureInfo.InvariantCulture);

        return real[0] is 'X' or 'Y' or 'Z' ? $"X0000{digits[..3]}{letters[int.Parse(digits[..3], CultureInfo.InvariantCulture) % 23]}" : $"0000{digits}{letters[int.Parse($"0000{digits}", CultureInfo.InvariantCulture) % 23]}";
    }

    private static string MaskNames(string text, List<(string Real, string Fake)> masked)
    {
        foreach (var (real, fake) in masked)
        {
            text = ReplaceIgnoringCaseAndAccents(text, TextNormaliser.Normalise(real), fake);
        }

        return text;
    }

    private string Business(string real)
    {
        if (!_people.TryGetValue(real, out var fake))
        {
            fake = $"COMERCIO FICTICIO {++_businesses:00}";
            _people[real] = fake;
        }

        return fake;
    }

    private string Person(string real)
    {
        if (!_people.TryGetValue(real, out var fake))
        {
            fake = $"PERSONA FICTICIA {_people.Count + 1:00}";
            _people[real] = fake;
        }

        return fake;
    }

    private static string ReplaceIgnoringCaseAndAccents(string text, string normalisedTerm, string replacement)
    {
        // Accent removal never changes the length of the common Latin letters, so positions line up.
        var normalised = TextNormaliser.Normalise(text);
        if (normalised.Length != text.Length)
        {
            return normalised.Contains(normalisedTerm, StringComparison.Ordinal) ? normalised.Replace(normalisedTerm, replacement, StringComparison.Ordinal) : text;
        }

        var builder = new System.Text.StringBuilder();
        var position = 0;
        while (true)
        {
            var found = normalised.IndexOf(normalisedTerm, position, StringComparison.Ordinal);
            if (found < 0)
            {
                builder.Append(text, position, text.Length - position);
                return builder.ToString();
            }

            builder.Append(text, position, found - position).Append(replacement);
            position = found + normalisedTerm.Length;
        }
    }

    /// <summary>A stable factor between 0.85 and 1.15 for a key.</summary>
    private decimal Factor(string key) => 0.85m + (_pseudo.Index(key, 301) / 1000m);

    private static string Perturb(string amount, decimal factor) =>
        decimal.TryParse(amount, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
            ? Math.Round(value * factor, 2).ToString("0.00", CultureInfo.InvariantCulture)
            : amount;

    /// <summary>Perturbs every <c>amount</c> property below the node (balances, credit limits, exchange amounts, ...).</summary>
    private static void PerturbMoney(JsonNode? node, decimal factor)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var property in obj.ToList())
                {
                    if (property.Key == "amount" && property.Value is JsonValue value && value.TryGetValue<string>(out var text))
                    {
                        obj[property.Key] = Perturb(text, factor);
                    }
                    else
                    {
                        PerturbMoney(property.Value, factor);
                    }
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    PerturbMoney(item, factor);
                }

                break;
        }
    }

    /// <summary>
    /// The sample is a subset, so real running balances cannot be kept. Instead the first booked item gets the (perturbed)
    /// closing balance and every older one is derived from it, which keeps <c>balance_after_transaction</c> consistent.
    /// </summary>
    private static void RecomputeBalances(List<JsonNode> transactions, JsonNode? balances)
    {
        var booked = transactions.Where(t => t["balance_after_transaction"] is not null && (string?)t["status"] == "BOOK").ToList();

        // A balance that cannot be rebuilt from the sample would be a perturbed copy of a real one: drop it instead.
        foreach (var transaction in transactions.Where(t => !booked.Contains(t)))
        {
            transaction.AsObject().Remove("balance_after_transaction");
        }

        var start = (balances?["balances"]?.AsArray() ?? []).FirstOrDefault(b => (string?)b?["balance_type"] is "CLBD" or "ITBD" or "CLAV") ?? balances?["balances"]?.AsArray().FirstOrDefault();
        if (booked.Count == 0 || start?["balance_amount"]?["amount"] is not JsonNode startAmount
            || !decimal.TryParse(startAmount.ToString(), NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var running))
        {
            foreach (var transaction in booked)
            {
                transaction.AsObject().Remove("balance_after_transaction");
            }

            return;
        }

        foreach (var transaction in booked)
        {
            transaction["balance_after_transaction"]!["amount"] = running.ToString("0.00", CultureInfo.InvariantCulture);
            var amount = decimal.Parse(transaction["transaction_amount"]!["amount"]!.ToString(), CultureInfo.InvariantCulture);
            running -= (string?)transaction["credit_debit_indicator"] == "CRDT" ? amount : -amount;
        }
    }

    /// <summary>Re-pages the sample so pagination (continuation_key) can be tested: pages of ten, a fake key on all but the last.</summary>
    private static void WritePages(string directory, List<JsonNode> transactions)
    {
        var pages = transactions.Chunk(PageSize).ToList();
        if (pages.Count == 0)
        {
            pages.Add([]);
        }

        for (var i = 0; i < pages.Count; i++)
        {
            var page = new JsonObject
            {
                ["transactions"] = new JsonArray(pages[i].Select(t => (JsonNode?)t).ToArray()),
                ["continuation_key"] = i < pages.Count - 1 ? $"fixture-page-{i + 2}" : null,
            };
            File.WriteAllText(Path.Combine(directory, $"transactions-page-{i + 1:000}.json"), page.ToJsonString(Indented));
        }
    }

    [GeneratedRegex(@"[\w.+-]+@[\w-]+\.[\w.-]+")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^(?:\d{2}-\d{2}-\d{4}|\d{4}-\d{2}-\d{2})$")]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"(?<![A-Za-z0-9])(?:\d{8}|[XYZ]\d{7})[A-Z](?![A-Za-z0-9])")]
    private static partial Regex DniPattern();

    // An IBAN, or digits possibly separated by spaces/dashes or masked, as card numbers and phone numbers are written.
    [GeneratedRegex(@"(?<iban>\b[A-Z]{2}\d{2}[A-Z0-9]{11,30}\b)|(?<run>[\d*Xx•](?:[\d*Xx• -]*[\d*Xx•])?)")]
    private static partial Regex IbanOrDigitRun();
}
