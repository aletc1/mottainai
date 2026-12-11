using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mottainai.SpikeTools;

/// <summary>
/// Reduces the remittance text of a transaction to an anonymous shape such as <c>COMPRA TARJ. #### MERCADONA &lt;W&gt;</c>. Digits
/// become <c>#</c>, own names and the counterparty's name become placeholders, free text after Bizum or transfer wording is
/// dropped, and a word survives only if it is common in the whole dump (a merchant or a bank phrase, not a person).
/// </summary>
public sealed partial class RemittanceTemplater
{
    // Prefixes, so "TRANSF.", "TRANSFERENCIA", "TRASP." and "TRASPASO" all start the free text that is dropped.
    public static readonly string[] FreeTextKeywords = ["BIZUM", "TRANSF", "TRASP", "TRF"];
    private static readonly string[] PartyKeys = ["creditor", "debtor"];

    private readonly HashSet<string> _commonWords;
    private readonly IReadOnlyList<string> _ownNames;

    /// <summary>A word is common when it appears in at least this many transactions (and at least 0.5 % of them).</summary>
    public RemittanceTemplater(IEnumerable<JsonNode> allTransactions, IReadOnlyList<string> ownNames)
    {
        _ownNames = ownNames;
        var all = allTransactions.ToList();
        var threshold = Math.Max(10, all.Count / 200);
        _commonWords = all
            .SelectMany(t => Words(TransactionClassifier.SearchText(t)).Distinct(StringComparer.Ordinal))
            .GroupBy(w => w, StringComparer.Ordinal)
            .Where(g => g.Count() >= threshold)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.Ordinal);
    }

    public string Template(JsonNode transaction)
    {
        var lines = (transaction["remittance_information"]?.AsArray() ?? []).Select(p => p?.GetValue<string>()).OfType<string>().ToList();
        if (lines.Count == 0 || lines.All(string.IsNullOrWhiteSpace))
        {
            return "<EMPTY>";
        }

        return Shape(string.Join(" | ", lines), transaction);
    }

    /// <summary>The bank's own description of the transaction code, shaped like a remittance: some banks put names in it.</summary>
    public string TemplateDescription(JsonNode transaction)
    {
        var description = (string?)transaction["bank_transaction_code"]?["description"];

        return string.IsNullOrWhiteSpace(description) ? "" : Shape(description, transaction);
    }

    private string Shape(string raw, JsonNode transaction)
    {
        var text = TextNormaliser.Normalise(raw);
        var counterparty = CounterpartyWords(transaction);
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
            Append(builder, MapToken(token, counterparty));
        }

        if (cut < text.Length)
        {
            Append(builder, "<TEXT>");
        }

        return builder.ToString().Trim();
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

    private string MapToken(string token, HashSet<string> counterparty)
    {
        if (token.Any(char.IsAsciiDigit))
        {
            return token.All(c => char.IsAsciiDigit(c) || c is '-' or '/' or '.' or ',' or '*') ? DigitsToHashes(token) : "<ID>";
        }

        var word = Regex.Replace(token, "[^A-Z]", "");
        if (word.Length == 0)
        {
            return token;
        }

        if (_ownNames.Any(n => n.Split(' ').Contains(word, StringComparer.Ordinal)) || counterparty.Contains(word))
        {
            return "<NAME>";
        }

        return _commonWords.Contains(word) || FreeTextKeywords.Any(k => word.StartsWith(k, StringComparison.Ordinal)) ? token : "<W>";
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

    private static HashSet<string> CounterpartyWords(JsonNode transaction) =>
        PartyKeys
            .Select(k => transaction[k]?["name"]?.GetValue<string>())
            .OfType<string>()
            .SelectMany(n => Words(TextNormaliser.Normalise(n)))
            .Where(w => w.Length >= 3)
            .ToHashSet(StringComparer.Ordinal);

    private static IEnumerable<string> Words(string normalisedText) =>
        WordPattern().Matches(normalisedText).Select(m => m.Value).Where(w => w.Length >= 2);

    [GeneratedRegex("[A-Z]+")]
    private static partial Regex WordPattern();

    [GeneratedRegex(@"\d+")]
    private static partial Regex DigitRun();
}
