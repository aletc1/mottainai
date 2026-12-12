using System.Text.Json;
using Mottainai.Web.Application.Abstractions;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;
using Mottainai.Web.Infrastructure.EnableBanking.Adapters;

namespace Mottainai.Web.Infrastructure.EnableBanking.Mapping;

/// <summary>
/// Pure functions from Enable Banking JSON to the internal model. A full IBAN never leaves here: only the masked form and the keyed hash. Each normalised
/// item also carries its own JSON exactly as received. A shape that cannot be read at all throws <see cref="FormatException"/>; one odd transaction is
/// reported in <see cref="NormalizedTransactionsPage.Skipped"/> instead of failing the page.
/// </summary>
public static class EnableBankingMapper
{
    public static NormalizedTransactionsPage MapTransactionsPage(JsonElement root, IIbanHasher hasher, IAspspAdapter adapter)
    {
        if (root.Arr("transactions") is not { } items)
        {
            throw new FormatException("The page has no transactions array.");
        }

        var transactions = new List<NormalizedTransaction>();
        var skipped = new List<SkippedItem>();
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            if (TryMapTransaction(item, hasher, out var transaction, out var reason))
            {
                transactions.Add(adapter.Adjust(transaction!, item));
            }
            else
            {
                skipped.Add(new SkippedItem(index, reason!));
            }

            index++;
        }

        var key = MappingText.NullIfBlank(root.Str("continuation_key"));

        return new NormalizedTransactionsPage(transactions, key, skipped);
    }

    public static bool TryMapTransaction(JsonElement item, IIbanHasher hasher, out NormalizedTransaction? transaction, out string? skipReason)
    {
        transaction = null;
        if (item.ValueKind != JsonValueKind.Object)
        {
            skipReason = SkipReasons.MalformedItem;

            return false;
        }

        var providerStatus = item.Str("status");
        var status = providerStatus switch
        {
            "BOOK" => TransactionStatus.Booked,
            "PDNG" => TransactionStatus.Pending,
            _ => (TransactionStatus?)null,
        };
        if (status is null)
        {
            skipReason = SkipReasons.UnsupportedStatus;

            return false;
        }

        if (!TryReadAmount(item, out var amount))
        {
            skipReason = SkipReasons.BadAmount;

            return false;
        }

        var bookingDate = item.Date("booking_date");
        var valueDate = item.Date("value_date");
        var transactionDate = item.Date("transaction_date");
        var (date, source) = bookingDate is { } b ? (b, BookingDateSource.Booking)
            : valueDate is { } v ? (v, BookingDateSource.Value)
            : transactionDate is { } t ? (t, BookingDateSource.Transaction)
            : (default, default);
        if (bookingDate is null && valueDate is null && transactionDate is null)
        {
            skipReason = SkipReasons.NoDate;

            return false;
        }

        // The counterparty is the other side: whoever got the money on a debit, whoever sent it on a credit.
        var isDebit = item.Str("credit_debit_indicator") == "DBIT";
        var party = item.Obj(isDebit ? "creditor" : "debtor");
        var partyAccount = item.Obj(isDebit ? "creditor_account" : "debtor_account");
        var (ibanMasked, ibanHash) = ReadIban(partyAccount, hasher);
        var code = item.Obj("bank_transaction_code");

        transaction = new NormalizedTransaction(
            RawJson: item.GetRawText(),
            ProviderStatus: providerStatus!,
            Status: status.Value,
            Amount: amount,
            BookingDate: date,
            BookingDateSource: source,
            ValueDate: valueDate,
            TransactionDate: transactionDate,
            CounterpartyName: MappingText.Clean(party?.Str("name")),
            CounterpartyIbanMasked: ibanMasked,
            CounterpartyIbanHash: ibanHash,
            Description: ReadDescription(item),
            Mcc: ReadMcc(item.Str("merchant_category_code")),
            BankTxCode: MappingText.NullIfBlank(code?.Str("code")),
            BankTxSubCode: MappingText.NullIfBlank(code?.Str("sub_code")),
            BankTxDescription: MappingText.Clean(code?.Str("description")),
            EntryReference: MappingText.NullIfBlank(item.Str("entry_reference")),
            TransactionId: MappingText.NullIfBlank(item.Str("transaction_id")));
        skipReason = null;

        return true;
    }

    public static NormalizedAccount MapAccount(JsonElement account, string fallbackUid, IIbanHasher hasher, IAspspAdapter adapter)
    {
        if (account.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("The account is not an object.");
        }

        var (ibanMasked, ibanHash) = ReadIban(account.Obj("account_id"), hasher);
        var mapped = new NormalizedAccount(
            Uid: MappingText.NullIfBlank(account.Str("uid")) ?? fallbackUid,
            IdentificationHash: MappingText.NullIfBlank(account.Str("identification_hash")),
            CashAccountType: MappingText.NullIfBlank(account.Str("cash_account_type")),
            Currency: MappingText.NullIfBlank(account.Str("currency")),
            Name: MappingText.Clean(account.Str("name")),
            Product: MappingText.Clean(account.Str("product")),
            Details: MappingText.Clean(account.Str("details")),
            Usage: MappingText.NullIfBlank(account.Str("usage")),
            IbanMasked: ibanMasked,
            IbanHash: ibanHash,
            RawJson: account.GetRawText());

        return adapter.Adjust(mapped, account);
    }

    /// <summary>A balance that cannot be read throws <see cref="FormatException"/>: there are few and each matters, so none is dropped silently.</summary>
    public static IReadOnlyList<NormalizedBalance> MapBalances(JsonElement root)
    {
        if (root.Arr("balances") is not { } items)
        {
            throw new FormatException("The response has no balances array.");
        }

        var balances = new List<NormalizedBalance>();
        foreach (var item in items.EnumerateArray())
        {
            var amountObject = item.Obj("balance_amount") ?? throw new FormatException("A balance has no amount.");
            var amount = amountObject.Amount("amount") ?? throw new FormatException("A balance has no readable amount.");
            var currency = amountObject.Str("currency") ?? throw new FormatException("A balance has no currency.");
            var type = MappingText.NullIfBlank(item.Str("balance_type")) ?? throw new FormatException("A balance has no type.");

            try
            {
                balances.Add(new NormalizedBalance(
                    type,
                    new Money(amount, Currency.Of(currency)),
                    item.Date("reference_date"),
                    item.Instant("last_change_date_time"),
                    MappingText.Clean(item.Str("name")),
                    item.GetRawText()));
            }
            catch (Exception exception) when (exception is ArgumentException)
            {
                throw new FormatException("A balance has an invalid amount or currency.", exception);
            }
        }

        return balances;
    }

    /// <summary>Only a well-formed value of the <c>iban</c> field counts: scheme-tagged "other" identifiers (BBAN, card numbers) are never read as IBANs.</summary>
    private static (MaskedIban?, IbanHash?) ReadIban(JsonElement? account, IIbanHasher hasher)
    {
        if (account?.Str("iban") is not { } iban)
        {
            return (null, null);
        }

        var normalised = Iban.Normalise(iban);
        if (!Iban.IsWellFormed(normalised))
        {
            return (null, null);
        }

        return (MaskedIban.From(normalised), hasher.Hash(normalised));
    }

    /// <summary>The API amount is always positive and the indicator gives the sign (CRDT +, DBIT -); a negative or unreadable amount, or an unknown indicator, is not guessed.</summary>
    private static bool TryReadAmount(JsonElement item, out Money amount)
    {
        amount = default;
        var node = item.Obj("transaction_amount");
        if (node?.Amount("amount") is not { } value || value < 0 || node.Value.Str("currency") is not { } currency)
        {
            return false;
        }

        var signed = item.Str("credit_debit_indicator") switch
        {
            "CRDT" => value,
            "DBIT" => -value,
            _ => (decimal?)null,
        };
        if (signed is null)
        {
            return false;
        }

        try
        {
            amount = new Money(signed.Value, Currency.Of(currency));

            return true;
        }
        catch (ArgumentException)
        {
            // Money rejects more than two decimals and amounts that do not fit numeric(18,2); Currency rejects anything but three capital letters.
            return false;
        }
    }

    private static string? ReadDescription(JsonElement item)
    {
        if (!item.TryGetProperty("remittance_information", out var remittance))
        {
            return null;
        }

        return remittance.ValueKind switch
        {
            JsonValueKind.String => MappingText.Clean(remittance.GetString()),
            JsonValueKind.Array => MappingText.Clean(string.Join(' ', remittance.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()))),
            _ => null,
        };
    }

    /// <summary>A merchant category code is four digits (ISO 18245); anything else is a hint that cannot be trusted and is dropped.</summary>
    private static string? ReadMcc(string? text) =>
        text is { Length: 4 } && text.All(char.IsAsciiDigit) ? text : null;
}
