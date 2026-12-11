using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mottainai.SpikeTools;

/// <summary>
/// Reduces the remittance text of a transaction to an anonymous shape such as <c>COMPRA TARJ. ###### &lt;W&gt;</c>. Digits
/// become <c>#</c>, own names and the counterparty's name become placeholders, and free text after Bizum, MobilePay or
/// transfer wording is dropped. A word survives only if it is in a fixed vocabulary of banking terms: frequency is not a
/// safe test, because a name that recurs (rent, a relative) is exactly as frequent as a merchant.
/// </summary>
public sealed partial class RemittanceTemplater
{
    // Prefixes, so "TRANSF.", "TRANSFERENCIA", "TRASP." and "TRASPASO" all start the free text that is dropped.
    public static readonly string[] FreeTextKeywords = ["BIZUM", "MOBILEPAY", "TRANSF", "TRASP", "TRF"];

    private static readonly string[] PartyKeys = ["creditor", "debtor"];

    // Banking wording (Spanish and English) that carries no personal data. Everything else becomes <W>.
    private static readonly HashSet<string> Vocabulary = new(StringComparer.Ordinal)
    {
        "COMPRA", "COMPRAS", "TARJ", "TARJETA", "TRJ", "PAGO", "PAGOS", "RECIBO", "RECIBOS", "ADEUDO", "DOMICILIACION", "DOMICILIADO",
        "INGRESO", "ABONO", "CARGO", "COMISION", "COMISIONES", "NOMINA", "PENSION", "LIQUIDACION", "LIQ", "CAJERO", "REINTEGRO",
        "EFECTIVO", "DISPOSICION", "SEPA", "DIRECT", "DEBIT", "CREDIT", "CARD", "PURCHASE", "PAYMENT", "ATM", "CASH", "WITHDRAWAL",
        "FEE", "FEES", "INTEREST", "INTERESES", "SALARY", "REFUND", "DEVOLUCION", "ANULACION", "IMPUESTO", "SEGURO", "PRESTAMO",
        "HIPOTECA", "CUOTA", "ONLINE", "INTERNET", "WEB", "APP", "CONTACTLESS", "VISA", "MASTERCARD", "DEBITO", "CREDITO", "EUR",
        "DE", "DEL", "LA", "EL", "A", "EN", "POR", "CON", "TO", "FROM", "FOR", "THE", "AND", "REF", "NUM", "FECHA", "CONCEPTO",
    };

    private readonly IReadOnlyList<string> _ownNames;
    private readonly HashSet<string> _allCounterpartyWords;

    public RemittanceTemplater(IEnumerable<JsonNode> allTransactions, IReadOnlyList<string> ownNames)
    {
        _ownNames = ownNames;

        // Every word of every counterparty name in the dump: used to keep names out of bank-code descriptions.
        _allCounterpartyWords = allTransactions.SelectMany(CounterpartyWords).Where(w => w.Length >= 4).ToHashSet(StringComparer.Ordinal);
    }

    public string Template(JsonNode transaction)
    {
        var lines = (transaction["remittance_information"]?.AsArray() ?? []).Select(p => p?.GetValue<string>()).OfType<string>().ToList();
        if (lines.Count == 0 || lines.All(string.IsNullOrWhiteSpace))
        {
            return "<EMPTY>";
        }

        return Shape(string.Join(" | ", lines), transaction, vocabularyOnly: true);
    }

    /// <summary>
    /// The bank's own description of the transaction code. It is usually a constant label worth showing, so it is shaped with
    /// a deny-list (names found anywhere in the dump) instead of the vocabulary; grouping by it and the minimum count keep
    /// one-off text out of the report.
    /// </summary>
    public string TemplateDescription(JsonNode transaction)
    {
        var description = (string?)transaction["bank_transaction_code"]?["description"];

        return string.IsNullOrWhiteSpace(description) ? "" : Shape(description, transaction, vocabularyOnly: false);
    }

    /// <summary>The index just after the word that contains <paramref name="index"/>.</summary>
    public static int EndOfWord(string text, int index)
    {
        var end = index;
        while (end < text.Length && text[end] is not (' ' or '|'))
        {
            end++;
        }

        return end;
    }

    private string Shape(string raw, JsonNode transaction, bool vocabularyOnly)
    {
        var text = TextNormaliser.Normalise(raw);
        var counterparty = CounterpartyWords(transaction).Where(w => w.Length >= 3).ToHashSet(StringComparer.Ordinal);
        var builder = new StringBuilder();

        var cut = text.Length;
        foreach (var keyword in FreeTextKeywords)
        {
            var index = text.IndexOf(keyword, StringComparison.Ordinal);
            if (index >= 0)
            {
                cut = Math.Min(cut, EndOfWord(text, index));
            }
        }

        foreach (var token in text[..cut].Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            Append(builder, MapToken(token, counterparty, vocabularyOnly));
        }

        if (cut < text.Length)
        {
            Append(builder, "<TEXT>");
        }

        return builder.ToString().Trim();
    }

    private string MapToken(string token, HashSet<string> counterparty, bool vocabularyOnly)
    {
        if (token.Any(char.IsAsciiDigit))
        {
            return token.All(c => char.IsAsciiDigit(c) || c is '-' or '/' or '.' or ',' or '*') ? DigitsToHashes(token) : "<ID>";
        }

        var word = NonLetters().Replace(token, "");
        if (word.Length == 0)
        {
            return token;
        }

        if (_ownNames.Any(n => n.Split(' ').Contains(word, StringComparer.Ordinal)) || counterparty.Contains(word))
        {
            return "<NAME>";
        }

        if (FreeTextKeywords.Any(k => word.StartsWith(k, StringComparison.Ordinal)) || Vocabulary.Contains(word))
        {
            return token;
        }

        if (vocabularyOnly)
        {
            return "<W>";
        }

        // Descriptions: a bank-defined label is kept unless it contains any name seen in the dump.
        return _allCounterpartyWords.Any(w => word.Contains(w, StringComparison.Ordinal)) ? "<NAME>" : token;
    }

    private static string DigitsToHashes(string token) => DigitRun().Replace(token, m => new string('#', Math.Min(m.Length, 6)));

    private static void Append(StringBuilder builder, string token)
    {
        // Consecutive placeholders collapse so "<W> <W> <W>" reads as one unknown phrase.
        if (token is "<W>" or "<NAME>" && builder.ToString().EndsWith(token, StringComparison.Ordinal))
        {
            return;
        }

        builder.Append(builder.Length == 0 ? "" : " ").Append(token);
    }

    private static IEnumerable<string> CounterpartyWords(JsonNode transaction) =>
        PartyKeys
            .Select(k => transaction[k]?["name"]?.GetValue<string>())
            .OfType<string>()
            .SelectMany(n => WordPattern().Matches(TextNormaliser.Normalise(n)).Select(m => m.Value));

    [GeneratedRegex("[A-Z]+")]
    private static partial Regex WordPattern();

    [GeneratedRegex("[^A-Z]")]
    private static partial Regex NonLetters();

    [GeneratedRegex(@"\d+")]
    private static partial Regex DigitRun();
}
