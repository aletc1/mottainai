using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.Transactions;

namespace Mottainai.Web.Application.Banking.Import;

/// <summary>
/// Decides what to insert, update and delete when an account's transactions arrive again (docs/decisions/0001-transaction-deduplication.md). Pure: it works on the rows already loaded and
/// changes the ones it updates, so it is tested without a database and importing the same data twice provably adds nothing.
/// <list type="bullet">
/// <item>A movement with an <c>entry_reference</c> is matched by it (an insert or an update in place). A reference that a response uses a second time is treated as having none, so two real
/// movements that share one are both kept.</item>
/// <item>A booked movement without one is matched by its content hash and counted: the bank returned <c>k</c> of them for a day and the database has <c>m</c>, so occurrences are
/// added only when <c>k &gt; m</c>. Which row is "the nth" does not matter. This is right only when the fetched window holds whole days.</item>
/// <item>Pending rows are a replaceable set: in the window, the ones the bank still returns are kept, new ones are inserted and the ones it no longer returns are deleted (only when the
/// pending request itself succeeded). A booked row is never turned back into a pending one. A booked row that disappears is never deleted.</item>
/// </list>
/// </summary>
public static class TransactionUpsert
{
    private const int MaxDescription = 2000;
    private const int MaxCounterparty = 500;
    private const int MaxCode = 200;
    private const int MaxReference = 200;

    /// <param name="accountId">The account the rows belong to.</param>
    /// <param name="fetched">Everything the bank returned for the window, booked and pending.</param>
    /// <param name="existing">The account's rows in the window (booking date on or after the earlier of the two start dates).</param>
    /// <param name="pendingFrom">Start of the pending window, or null when the pending request failed: then no pending row is deleted.</param>
    public static TransactionUpsertPlan Plan(
        Guid accountId, IReadOnlyList<NormalizedTransaction> fetched, IReadOnlyList<Transaction> existing, DateOnly? pendingFrom)
    {
        var plan = new TransactionUpsertPlan();
        var byReference = existing.Where(e => e.EntryReference is not null).ToDictionary(e => e.EntryReference!, StringComparer.Ordinal);
        var usedReferences = new HashSet<string>(StringComparer.Ordinal);
        var kept = new HashSet<Guid>();
        var booked = new Dictionary<string, List<NormalizedTransaction>>(StringComparer.Ordinal);
        var pending = new Dictionary<string, List<NormalizedTransaction>>(StringComparer.Ordinal);

        foreach (var item in fetched)
        {
            var reference = Reference(item.EntryReference);
            if (reference is not null && usedReferences.Add(reference))
            {
                if (!byReference.TryGetValue(reference, out var row))
                {
                    plan.Insert.Add(ToEntity(accountId, item, reference, occurrence: 0));
                    plan.New++;
                }
                else
                {
                    kept.Add(row.Id);
                    if (!(row.Status == TransactionStatus.Booked && item.Status == TransactionStatus.Pending) && Apply(row, item))
                    {
                        plan.Updated++;
                    }
                }

                continue;
            }

            var group = item.Status == TransactionStatus.Booked ? booked : pending;
            var key = HashOf(item);
            if (!group.TryGetValue(key, out var list))
            {
                group[key] = list = [];
            }

            list.Add(item);
        }

        foreach (var (hash, items) in booked)
        {
            var rows = existing.Where(e => e.EntryReference is null && e.Status == TransactionStatus.Booked && e.ContentHash == hash).ToList();
            var taken = rows.Select(e => e.Occurrence).ToHashSet();
            foreach (var item in items.Skip(rows.Count))
            {
                short occurrence = 0;
                while (!taken.Add(occurrence))
                {
                    occurrence++;
                }

                plan.Insert.Add(ToEntity(accountId, item, null, occurrence));
                plan.New++;
            }
        }

        foreach (var (hash, items) in pending)
        {
            var rows = existing.Where(e => e.EntryReference is null && e.Status == TransactionStatus.Pending && e.ContentHash == hash).ToList();
            kept.UnionWith(rows.Take(items.Count).Select(e => e.Id));
            foreach (var item in items.Skip(rows.Count))
            {
                plan.Insert.Add(ToEntity(accountId, item, null, occurrence: 0));
                plan.New++;
            }
        }

        if (pendingFrom is { } from)
        {
            plan.Delete.AddRange(existing.Where(e => e.Status == TransactionStatus.Pending && e.BookingDate >= from && !kept.Contains(e.Id)));
        }

        return plan;
    }

    /// <summary>A new row. The hash is computed here, once, from the bank's text as the mapper left it, and never recomputed from what the database stores.</summary>
    public static Transaction ToEntity(Guid accountId, NormalizedTransaction item, string? entryReference, short occurrence) =>
        new()
        {
            BankAccountId = accountId,
            Source = TransactionSource.EnableBanking,
            EntryReference = entryReference,
            ContentHash = HashOf(item),
            Occurrence = occurrence,
            Status = item.Status,
            BookingDate = item.BookingDate,
            ValueDate = item.ValueDate,
            Amount = item.Amount,
            CounterpartyName = Cap(item.CounterpartyName, MaxCounterparty),
            CounterpartyIbanHash = item.CounterpartyIbanHash,
            Description = Cap(item.Description, MaxDescription),
            Mcc = item.Mcc,
            BankTxCode = Cap(item.BankTxCode, MaxCode),
            BankTxSubCode = Cap(item.BankTxSubCode, MaxCode),
            Raw = RawPayloadSanitizer.Sanitise(item.RawJson),
            MovementType = item.Amount.Amount < 0 ? MovementType.Expense : MovementType.Income,
        };

    public static string HashOf(NormalizedTransaction item) =>
        ContentHash.Compute(item.BookingDate, item.Amount.Amount, item.Amount.Currency.Code, item.Description, item.CounterpartyName, item.BankTxCode, item.BankTxSubCode);

    /// <summary>Updates the fields the bank owns. What the family decided (category, movement type, pairing) and the hash are left alone. Returns whether anything changed.</summary>
    private static bool Apply(Transaction row, NormalizedTransaction item)
    {
        var changed = false;
        changed |= Set(row.Status, item.Status, v => row.Status = v);
        changed |= Set(row.BookingDate, item.BookingDate, v => row.BookingDate = v);
        changed |= Set(row.ValueDate, item.ValueDate, v => row.ValueDate = v);
        changed |= Set(row.Amount, item.Amount, v => row.Amount = v);
        changed |= Set(row.CounterpartyName, Cap(item.CounterpartyName, MaxCounterparty), v => row.CounterpartyName = v);
        changed |= Set(row.CounterpartyIbanHash, item.CounterpartyIbanHash, v => row.CounterpartyIbanHash = v);
        changed |= Set(row.Description, Cap(item.Description, MaxDescription), v => row.Description = v);
        changed |= Set(row.Mcc, item.Mcc, v => row.Mcc = v);
        changed |= Set(row.BankTxCode, Cap(item.BankTxCode, MaxCode), v => row.BankTxCode = v);
        changed |= Set(row.BankTxSubCode, Cap(item.BankTxSubCode, MaxCode), v => row.BankTxSubCode = v);
        if (changed)
        {
            row.Raw = RawPayloadSanitizer.Sanitise(item.RawJson);
        }

        return changed;
    }

    private static bool Set<T>(T current, T incoming, Action<T> assign)
    {
        if (EqualityComparer<T>.Default.Equals(current, incoming))
        {
            return false;
        }

        assign(incoming);

        return true;
    }

    private static string? Reference(string? reference) => string.IsNullOrWhiteSpace(reference) ? null : Cap(reference.Trim(), MaxReference);

    private static string? Cap(string? text, int max) => text is { } value && value.Length > max ? value[..max] : text;
}
