using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Mottainai.Web.Domain.Transactions;

/// <summary>
/// Fingerprint of a transaction that has no <c>entry_reference</c> (see docs/decisions/0001-transaction-deduplication.md).
/// It is a plain SHA-256, not an HMAC: it only hashes what the row already stores. The booking date is part of it, so the
/// occurrence counter that makes two identical coffees distinct is per day.
/// </summary>
public static class ContentHash
{
    private const string Version = "v1";

    public static string Compute(
        DateOnly bookingDate,
        decimal signedAmount,
        string currency,
        string? description,
        string? counterpartyName,
        string? bankTransactionCode,
        string? bankTransactionSubCode)
    {
        var canonical = string.Join(
            '|',
            Version,
            bookingDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            signedAmount.ToString("F2", CultureInfo.InvariantCulture),
            currency,
            Normalise(description),
            Normalise(counterpartyName),
            Normalise(bankTransactionCode),
            Normalise(bankTransactionSubCode));

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    /// <summary>Unicode NFKD, no diacritics, upper-case, single spaces.</summary>
    public static string Normalise(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var lastWasSpace = true;
        foreach (var c in text.Normalize(NormalizationForm.FormKD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                }

                lastWasSpace = true;
                continue;
            }

            builder.Append(char.ToUpperInvariant(c));
            lastWasSpace = false;
        }

        return builder.ToString().TrimEnd();
    }
}
