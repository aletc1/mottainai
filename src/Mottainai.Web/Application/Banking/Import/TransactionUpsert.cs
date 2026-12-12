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
/// <item>Pending rows are kept, never deleted (docs/decisions/0008-pending-booked-reconciliation.md): the ones the bank still returns stay, new ones are inserted, and the ones it no longer
/// returns are matched to the booked row that replaced them, else flagged and, after some days, cancelled (only when the pending request itself succeeded). A booked row is never turned back
/// into a pending one, and a booked row that disappears is flagged for review, never deleted.</item>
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
    /// <param name="existing">The account's rows in the window (booking date on or after the earliest start date), and the ones whose reference came back.</param>
    /// <param name="settings">The windows the bank answered for, and the instant the run works at.</param>
    public static TransactionUpsertPlan Plan(Guid accountId, IReadOnlyList<NormalizedTransaction> fetched, IReadOnlyList<Transaction> existing, ReconcileSettings settings)
    {
        var plan = new TransactionUpsertPlan();
        var byReference = existing.Where(e => e.EntryReference is not null).ToDictionary(e => e.EntryReference!, StringComparer.Ordinal);
        var usedReferences = new HashSet<string>(StringComparer.Ordinal);
        var kept = new HashSet<Guid>();
        var converted = new HashSet<Guid>();
        var booked = new Dictionary<string, List<NormalizedTransaction>>(StringComparer.Ordinal);
        var pending = new Dictionary<string, List<NormalizedTransaction>>(StringComparer.Ordinal);

        foreach (var item in fetched)
        {
            var reference = Reference(item.EntryReference);
            if (reference is not null && usedReferences.Add(reference))
            {
                if (!byReference.TryGetValue(reference, out var row))
                {
                    var inserted = ToEntity(accountId, item, reference, occurrence: 0);
                    plan.Insert.Add(inserted);
                    plan.New++;
                    if (inserted.Status == TransactionStatus.Booked)
                    {
                        plan.ChangedBooked.Add(inserted);
                    }
                }
                else
                {
                    kept.Add(row.Id);
                    UpdateReferenced(row, item, plan, converted);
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

                var inserted = ToEntity(accountId, item, null, occurrence);
                plan.Insert.Add(inserted);
                plan.ChangedBooked.Add(inserted);
                plan.New++;
            }
        }

        foreach (var (hash, items) in pending)
        {
            var rows = existing.Where(e => e.EntryReference is null && e.Status == TransactionStatus.Pending && e.ContentHash == hash).ToList();
            foreach (var row in rows.Take(items.Count))
            {
                kept.Add(row.Id);
                if (row.MissingFromSourceAt is not null)
                {
                    row.MissingFromSourceAt = null; // Back in the bank's answer: the wait to cancel it starts over, as for a row with a reference.
                    plan.Updated++;
                }
            }

            foreach (var item in items.Skip(rows.Count))
            {
                plan.Insert.Add(ToEntity(accountId, item, null, occurrence: 0));
                plan.New++;
            }
        }

        ReconcilePending(plan, existing, kept, converted, settings);
        if (settings.BookedFrom is { } bookedFrom && fetched.Any(i => i.Status == TransactionStatus.Booked))
        {
            // A bank that answers nothing for a window that holds the last known movement is more likely failing than reversing everything: then nothing is flagged.
            FlagMissingBooked(plan, existing, kept, converted, booked, bookedFrom, settings.Now);
        }

        return plan;
    }

    /// <summary>A movement the bank returned under a reference already stored: it changes in place, a pending one that comes back booked is reconciled, a flag is cleared.</summary>
    private static void UpdateReferenced(Transaction row, NormalizedTransaction item, TransactionUpsertPlan plan, HashSet<Guid> converted)
    {
        if (row.Status == TransactionStatus.Booked && item.Status == TransactionStatus.Pending)
        {
            return; // A booked row is never turned back into a pending one.
        }

        if (row.Status == TransactionStatus.Superseded && item.Status == TransactionStatus.Pending)
        {
            return; // Already replaced by a booked row; the bank still listing the hold changes nothing.
        }

        var wasPending = row.Status == TransactionStatus.Pending;
        var wasBookingDate = row.BookingDate;
        var changed = Apply(row, item);
        if (row.Status != TransactionStatus.Superseded && row.SupersededById is not null)
        {
            row.SupersededById = null; // A reference that comes back booked after being superseded is the bank's own row again.
            changed = true;
        }

        if (row.MissingFromSourceAt is not null)
        {
            row.MissingFromSourceAt = null;
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        plan.Updated++;
        if (row.Status == TransactionStatus.Booked)
        {
            plan.ChangedBooked.Add(row);
        }

        if (wasPending && row.Status == TransactionStatus.Booked)
        {
            // The same reference in both states: the plain case of 0008.
            converted.Add(row.Id);
            plan.Reconciled++;
            plan.Reconciliations.Add(new PendingMatch(row, row, "reference", row.BookingDate.DayNumber - wasBookingDate.DayNumber));
        }
    }

    /// <summary>Pending rows the bank stopped returning: matched to the booked row that replaced them, else flagged and, after some days, cancelled. Nothing is deleted.</summary>
    private static void ReconcilePending(TransactionUpsertPlan plan, IReadOnlyList<Transaction> existing, HashSet<Guid> kept, HashSet<Guid> converted, ReconcileSettings settings)
    {
        if (settings.PendingFrom is not { } from)
        {
            return; // The pending request failed: nothing is known about what disappeared.
        }

        var disappeared = existing.Where(e => e.Status == TransactionStatus.Pending && e.BookingDate >= from && !kept.Contains(e.Id)).ToList();
        if (disappeared.Count == 0)
        {
            return;
        }

        var replaced = existing.Where(e => e.Status == TransactionStatus.Superseded && e.SupersededById is not null).Select(e => e.SupersededById!.Value).ToHashSet();
        var candidates = plan.Insert.Where(t => t.Status == TransactionStatus.Booked)
            .Concat(existing.Where(e => e.Status == TransactionStatus.Booked && !converted.Contains(e.Id) && !replaced.Contains(e.Id)))
            .ToList();

        var matched = new HashSet<Guid>();
        foreach (var match in PendingReconciler.Match(disappeared, candidates))
        {
            var (pending, replacement) = (match.Pending, match.Booked);
            pending.Status = TransactionStatus.Superseded;
            pending.SupersededById = replacement.Id;
            if (pending.ManualLocked && !replacement.ManualLocked)
            {
                // What a person decided about the hold (its category or its type) is not lost when the booked row takes its place, and it stays locked against the rules.
                // A category is carried only if the booked row has none; the person's tags are carried by the importer, which saves them.
                if (pending.CategoryId is not null && replacement.CategoryId is null)
                {
                    replacement.CategoryId = pending.CategoryId;
                    replacement.ClassificationSource = pending.ClassificationSource;
                    replacement.RuleId = null;
                }

                replacement.MovementType = pending.MovementType;
                replacement.ManualLocked = true;
                replacement.ChangeSetId = pending.ChangeSetId;
            }

            matched.Add(pending.Id);
            plan.Reconciled++;
            plan.Reconciliations.Add(match);
            if (!plan.ChangedBooked.Contains(replacement))
            {
                plan.ChangedBooked.Add(replacement);
            }
        }

        foreach (var row in disappeared.Where(r => !matched.Contains(r.Id)))
        {
            if (row.MissingFromSourceAt is not { } since)
            {
                row.MissingFromSourceAt = settings.Now;
            }
            else if (settings.Now - since >= TimeSpan.FromDays(settings.PendingCancelAfterDays))
            {
                row.Status = TransactionStatus.Cancelled;
                plan.Cancelled++;
            }
        }
    }

    /// <summary>
    /// Booked rows inside the window the bank did not return are flagged for review and never deleted (deleting would shift the occurrence number of every identical row after it). A flag
    /// clears when the row comes back. For identical rows only counts can be compared: of <c>m</c> stored rows of a day and <c>k</c> returned, the <c>m - k</c> with the highest occurrence are flagged.
    /// </summary>
    private static void FlagMissingBooked(
        TransactionUpsertPlan plan, IReadOnlyList<Transaction> existing, HashSet<Guid> kept, HashSet<Guid> converted, Dictionary<string, List<NormalizedTransaction>> booked, DateOnly from, DateTimeOffset now)
    {
        foreach (var row in existing.Where(e => e.Status == TransactionStatus.Booked && e.EntryReference is not null && e.BookingDate >= from && !kept.Contains(e.Id) && !converted.Contains(e.Id)))
        {
            Flag(row, plan, now);
        }

        foreach (var group in existing.Where(e => e.Status == TransactionStatus.Booked && e.EntryReference is null && e.BookingDate >= from).GroupBy(e => e.ContentHash))
        {
            var returned = booked.TryGetValue(group.Key, out var items) ? items.Count : 0;
            var ordered = group.OrderBy(e => e.Occurrence).ToList();
            foreach (var row in ordered.Take(returned))
            {
                if (row.MissingFromSourceAt is not null)
                {
                    row.MissingFromSourceAt = null;
                    plan.Updated++;
                }
            }

            foreach (var row in ordered.Skip(returned))
            {
                Flag(row, plan, now);
            }
        }
    }

    private static void Flag(Transaction row, TransactionUpsertPlan plan, DateTimeOffset now)
    {
        if (row.MissingFromSourceAt is null)
        {
            row.MissingFromSourceAt = now;
            plan.Missing++;
        }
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
            MovementType = MovementType.Unknown, // the post-sync pipeline decides (MovementTypeStep)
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
