using System.Text.Json.Nodes;

namespace Mottainai.SpikeTools;

/// <summary>
/// Keyword heuristics for the kinds of movement the spike asks about. The keywords are Spanish bank wording and are only a
/// first cut: the report relies on the bank code and template distributions, this just gives comparable counts.
/// </summary>
public static class TransactionClassifier
{
    public static TransactionClass Classify(JsonNode transaction, IReadOnlySet<string> ownIbans)
    {
        var text = SearchText(transaction);

        if (CounterpartyIbans(transaction).Any(ownIbans.Contains))
        {
            return TransactionClass.OwnTransfer;
        }

        if (text.Contains("BIZUM", StringComparison.Ordinal))
        {
            return TransactionClass.Bizum;
        }

        var card = text.Contains("TARJ", StringComparison.Ordinal) || text.Contains("VISA", StringComparison.Ordinal) || text.Contains("MASTERCARD", StringComparison.Ordinal);
        if (card && (text.Contains("LIQUIDACION", StringComparison.Ordinal) || text.Contains("LIQ.", StringComparison.Ordinal)))
        {
            return TransactionClass.CardSettlement;
        }

        if (transaction["merchant_category_code"] is not null || (card && (text.Contains("COMPRA", StringComparison.Ordinal) || text.Contains("PAGO", StringComparison.Ordinal))))
        {
            return TransactionClass.CardPurchase;
        }

        if (text.Contains("RECIBO", StringComparison.Ordinal) || text.Contains("ADEUDO", StringComparison.Ordinal) || text.Contains("DOMICIL", StringComparison.Ordinal))
        {
            return TransactionClass.SepaDebit;
        }

        if (text.Contains("TRANSFER", StringComparison.Ordinal) || text.Contains("TRASPASO", StringComparison.Ordinal) || text.Contains("TRF", StringComparison.Ordinal))
        {
            return TransactionClass.Transfer;
        }

        return TransactionClass.Other;
    }

    /// <summary>Remittance text plus the bank's own description of the transaction code, upper case without accents.</summary>
    public static string SearchText(JsonNode transaction)
    {
        var parts = (transaction["remittance_information"]?.AsArray() ?? []).Select(p => p?.GetValue<string>()).OfType<string>().ToList();
        if (transaction["bank_transaction_code"]?["description"]?.GetValue<string>() is { } description)
        {
            parts.Add(description);
        }

        return TextNormaliser.Normalise(string.Join(" | ", parts));
    }

    public static IEnumerable<string> CounterpartyIbans(JsonNode transaction)
    {
        foreach (var key in new[] { "creditor_account", "debtor_account" })
        {
            if (transaction[key]?["iban"]?.GetValue<string>() is { } iban)
            {
                yield return iban;
            }
        }
    }
}
