using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Banking.Import;

/// <summary>
/// Imports one account: its details, its balances and its transactions, with the longest history the bank gives (first import) or from a week before the last booked movement (every later
/// one). It runs on its own <see cref="IAppDbContext"/> (one per account), so a failure leaves nothing half-tracked for the next account. Idempotent: what <see cref="TransactionUpsert"/>
/// finds already stored is not stored again.
/// </summary>
public sealed partial class AccountImporter(IAppDbContext db, IBankDataProvider provider, ISyncSettings settings, IPostSyncPipeline postSync, TimeProvider clock, ILogger<AccountImporter> logger)
{
    private const int SaveEvery = 1000;
    private const int PendingWindowDays = 90;
    private const int MaxBalanceType = 20;

    public async Task<AccountImportResult> ImportAsync(AccountImportRequest request, CancellationToken cancellationToken)
    {
        var account = await db.BankAccounts.SingleAsync(a => a.Id == request.AccountId, cancellationToken);
        var uid = account.EbAccountUid ?? throw new InvalidOperationException("The account has no uid in this session.");
        string? soft = null;

        try
        {
            var details = await WithPsuAsync(request, call => provider.GetAccountDetailsAsync(call, uid, cancellationToken));
            if (details.IbanHash is { } hash && account.IbanHash is null)
            {
                // The same real account reached through another identification hash (the bank's handle for it differs between connections): not imported twice.
                var twin = await db.BankAccounts.Where(a => a.Id != account.Id && a.IbanHash == hash).Select(a => (Guid?)a.Id).FirstOrDefaultAsync(cancellationToken);
                if (twin is { } twinId)
                {
                    return AccountImportResult.DuplicateOf(twinId);
                }
            }

            ApplyDetails(account, details);
        }
        catch (BankProviderException exception) when (!ImportErrorCodes.EndsSession(exception) && exception is not AspspRateLimitedException)
        {
            soft = "details-failed";
        }

        var now = clock.GetUtcNow();
        try
        {
            var balances = await WithPsuAsync(request, call => provider.GetBalancesAsync(call, uid, cancellationToken));
            await AddBalanceSnapshotsAsync(account.Id, balances, now, cancellationToken);
        }
        catch (BankProviderException exception) when (!ImportErrorCodes.EndsSession(exception) && exception is not AspspRateLimitedException)
        {
            soft ??= "balances-failed";
        }

        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var lastBooked = await db.Transactions.Where(t => t.BankAccountId == account.Id && t.Status == TransactionStatus.Booked).MaxAsync(t => (DateOnly?)t.BookingDate, cancellationToken);
        var incremental = !request.Initial && lastBooked is not null;

        List<NormalizedTransaction> fetched;
        int skipped;
        string strategy;
        DateOnly? bookedFrom = null;
        if (incremental)
        {
            // A week of overlap (Sync:OverlapDays), so a movement the bank booked late or changed is read again.
            bookedFrom = lastBooked!.Value.AddDays(-settings.OverlapDays);
            (fetched, skipped) = await FetchAsync(request, uid, new TransactionsRequest(DateFrom: bookedFrom), cancellationToken);
            strategy = HistoryLadder.IncrementalLabel;
        }
        else
        {
            (fetched, skipped, strategy) = await FetchDeepestAsync(request, uid, today, cancellationToken);
        }

        // The pending movements are a separate request, and a bank that cannot answer it must not cost the booked ones: then no pending row is pruned either.
        // From the earlier of the overlap and the oldest pending row still open, so a hold that is old by now is read again and can be reconciled or cancelled; never further back than the cap.
        var pendingFloor = today.AddDays(-PendingWindowDays);
        DateOnly? pendingFrom = pendingFloor;
        if (incremental)
        {
            var oldestOpen = await db.Transactions.Where(t => t.BankAccountId == account.Id && t.Status == TransactionStatus.Pending).MinAsync(t => (DateOnly?)t.BookingDate, cancellationToken);
            var overlapStart = bookedFrom!.Value;
            var reach = oldestOpen is { } open && open > pendingFloor ? open : oldestOpen is null ? overlapStart : pendingFloor;
            pendingFrom = reach < overlapStart ? reach : overlapStart;
        }

        try
        {
            var (pending, pendingSkipped) = await FetchAsync(request, uid, new TransactionsRequest(DateFrom: pendingFrom, Status: BankTransactionStatusFilter.Pending), cancellationToken);
            fetched.AddRange(WithoutThoseAlreadyReturned(pending, fetched));
            skipped += pendingSkipped;
        }
        catch (BankProviderException exception) when (!ImportErrorCodes.EndsSession(exception) && exception is not AspspRateLimitedException)
        {
            pendingFrom = null;
            soft ??= "pending-unavailable";
        }

        // The rows already stored that the answer can be compared with: from the earliest date either request reached.
        DateOnly? windowStart = fetched.Count == 0 ? null : fetched.Min(t => t.BookingDate);
        if (pendingFrom is { } pendingStart && (windowStart is null || pendingStart < windowStart))
        {
            windowStart = pendingStart;
        }

        if (bookedFrom is { } bookedStart && (windowStart is null || bookedStart < windowStart))
        {
            windowStart = bookedStart;
        }

        // A hold stored as pending under its transaction date can come back booked under a later date, with the same reference: it must be found even if it is older than the window.
        var references = incremental ? fetched.Select(t => t.EntryReference).Where(r => !string.IsNullOrEmpty(r)).Distinct().ToList() : [];
        var existing = windowStart is { } start
            ? await db.Transactions.Where(t => t.BankAccountId == account.Id && (t.BookingDate >= start || (t.EntryReference != null && references.Contains(t.EntryReference)))).ToListAsync(cancellationToken)
            : [];
        var plan = TransactionUpsert.Plan(account.Id, fetched, existing, new ReconcileSettings(now, pendingFrom, bookedFrom, settings.PendingCancelAfterDays));

        for (var offset = 0; offset < plan.Insert.Count; offset += SaveEvery)
        {
            db.Transactions.AddRange(plan.Insert.Skip(offset).Take(SaveEvery));
            await db.SaveChangesAsync(cancellationToken);
        }

        foreach (var match in plan.Reconciliations)
        {
            // Ids and the rule only: never an amount or a text.
            db.AuditLog.Add(AuditEntries.Create(null, "transaction.reconciled", now, nameof(Transaction), match.Booked.Id.ToString(), new { pendingId = match.Pending.Id, bookedId = match.Booked.Id, rule = match.Rule, dayDelta = match.DayDelta }));
        }

        // The tags a person put on a hold go to the booked row that replaces it.
        await CarryManualTagsAsync(plan.Reconciliations, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // The classification hook, on what this sync changed. Its failure never costs the import: the rows are stored, and a type still missing is found again by the next run.
        try
        {
            await postSync.RunAsync(account.Id, [.. plan.ChangedBooked.Select(t => t.Id)], request.RunId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogPostSyncFailed(logger, account.Id, exception.GetType().Name);
            soft ??= "post-sync-failed";
        }

        var dates = fetched.Select(t => t.BookingDate).ToList();

        return new AccountImportResult(
            plan.New, plan.Updated, skipped, dates.Count == 0 ? null : dates.Min(), dates.Count == 0 ? null : dates.Max(), strategy, soft,
            Reconciled: plan.Reconciled, Cancelled: plan.Cancelled, Missing: plan.Missing, ChangedBooked: [.. plan.ChangedBooked.Select(t => t.Id)]);
    }

    private async Task CarryManualTagsAsync(List<PendingMatch> matches, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (matches.Count == 0)
        {
            return;
        }

        // A pending row that turned booked in place is the same row: it already has its tags.
        var moved = matches.Where(m => m.Pending.Id != m.Booked.Id).ToList();
        if (moved.Count == 0)
        {
            return;
        }

        var pendingIds = moved.Select(m => m.Pending.Id).ToList();
        var bookedIds = moved.Select(m => m.Booked.Id).Distinct().ToList();
        var carried = (await db.TransactionTags.Where(t => pendingIds.Contains(t.TransactionId) && t.Source == TagSource.Manual).ToListAsync(cancellationToken)).ToLookup(t => t.TransactionId);
        // The booked row may already carry the tag (and two holds can end on one booked row): the key (movement, tag) is unique.
        var present = (await db.TransactionTags.Where(t => bookedIds.Contains(t.TransactionId)).Select(t => new { t.TransactionId, t.TagId }).ToListAsync(cancellationToken))
            .Select(t => (t.TransactionId, t.TagId)).ToHashSet();
        foreach (var match in moved)
        {
            foreach (var tag in carried[match.Pending.Id])
            {
                if (present.Add((match.Booked.Id, tag.TagId)))
                {
                    db.TransactionTags.Add(new TransactionTag { TransactionId = match.Booked.Id, TagId = tag.TagId, Source = TagSource.Manual, ChangeSetId = tag.ChangeSetId, CreatedAt = now });
                }
            }
        }
    }

    /// <summary>
    /// The first import. <c>strategy=longest</c> asks the bank for its deepest history, but one bank answered an empty page while the account held years of movements, so an empty answer
    /// is followed by explicit windows, deepest first (a bank refuses a window it cannot serve and the next shorter one is tried). The label of what worked is kept as the history depth.
    /// </summary>
    private async Task<(List<NormalizedTransaction> Items, int Skipped, string Strategy)> FetchDeepestAsync(AccountImportRequest request, string uid, DateOnly today, CancellationToken cancellationToken)
    {
        if (provider.GetAspspTraits(request.Aspsp).LongestStrategyIsReliable)
        {
            try
            {
                var (items, skipped) = await FetchAsync(request, uid, new TransactionsRequest(Strategy: TransactionsStrategy.Longest), cancellationToken);
                if (items.Count > 0)
                {
                    return (items, skipped, HistoryLadder.LongestLabel);
                }
            }
            catch (TransactionsPeriodRejectedException)
            {
                // Falls through to the windows.
            }
        }

        (List<NormalizedTransaction> Items, int Skipped, string Strategy) last = ([], 0, HistoryLadder.Windows(today)[^1].Label);
        foreach (var window in HistoryLadder.Windows(today))
        {
            try
            {
                var (items, skipped) = await FetchAsync(request, uid, new TransactionsRequest(DateFrom: window.DateFrom), cancellationToken);
                last = (items, skipped, window.Label);
                if (items.Count > 0)
                {
                    return last;
                }
            }
            catch (TransactionsPeriodRejectedException)
            {
                // This bank cannot serve a window this deep: try a shorter one.
            }
        }

        return last;
    }

    private async Task<(List<NormalizedTransaction> Items, int Skipped)> FetchAsync(AccountImportRequest request, string uid, TransactionsRequest first, CancellationToken cancellationToken)
    {
        while (true)
        {
            var items = new List<NormalizedTransaction>();
            var skipped = 0;
            try
            {
                await foreach (var page in TransactionPaging.ReadAllAsync(provider, Call(request), uid, first, cancellationToken))
                {
                    items.AddRange(page.Transactions);
                    skipped += page.Skipped.Count;
                }

                return (items, skipped);
            }
            catch (PsuHeadersRejectedException) when (request.Psu.Current is not null)
            {
                // All or none: the bank does not want them, so none from now on, and this request starts over.
                request.Psu.Current = null;
            }
        }
    }

    private static async Task<T> WithPsuAsync<T>(AccountImportRequest request, Func<BankCall, Task<T>> call)
    {
        while (true)
        {
            try
            {
                return await call(Call(request));
            }
            catch (PsuHeadersRejectedException) when (request.Psu.Current is not null)
            {
                request.Psu.Current = null;
            }
        }
    }

    private static BankCall Call(AccountImportRequest request) => new(request.Connector, request.Aspsp, request.Psu.Current);

    /// <summary>A bank may return the pending movements in the main answer as well: what the pending request repeats is not added twice.</summary>
    private static IEnumerable<NormalizedTransaction> WithoutThoseAlreadyReturned(List<NormalizedTransaction> pending, List<NormalizedTransaction> main)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var item in main.Where(t => t.Status == TransactionStatus.Pending))
        {
            var key = KeyOf(item);
            seen[key] = seen.GetValueOrDefault(key) + 1;
        }

        foreach (var item in pending)
        {
            var key = KeyOf(item);
            if (seen.GetValueOrDefault(key) > 0)
            {
                seen[key]--;
            }
            else
            {
                yield return item;
            }
        }
    }

    private static string KeyOf(NormalizedTransaction item) => string.IsNullOrWhiteSpace(item.EntryReference) ? "h:" + TransactionUpsert.HashOf(item) : "r:" + item.EntryReference.Trim();

    private static void ApplyDetails(BankAccount account, NormalizedAccount details)
    {
        account.Name = Cap(details.Name, 200) ?? account.Name;
        account.Product = Cap(details.Product, 200) ?? account.Product;
        account.CashAccountType = details.CashAccountType ?? account.CashAccountType;
        account.IbanMasked ??= details.IbanMasked;
        account.IbanHash ??= details.IbanHash;
        if (details.Currency is { } code && code.Length == 3 && code.All(char.IsAsciiLetterUpper))
        {
            account.Currency = Currency.Of(code);
        }
    }

    /// <summary>A snapshot per balance type, but only when it changed since the last one: a manual sync that finds the same balance adds nothing.</summary>
    private async Task AddBalanceSnapshotsAsync(Guid accountId, IReadOnlyList<NormalizedBalance> balances, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var latest = (await db.Balances.Where(b => b.BankAccountId == accountId).OrderByDescending(b => b.FetchedAt).Take(50).ToListAsync(cancellationToken))
            .GroupBy(b => b.BalanceType)
            .ToDictionary(g => g.Key, g => g.First());
        foreach (var balance in balances)
        {
            var type = Cap(balance.BalanceType, MaxBalanceType)!;
            if (latest.TryGetValue(type, out var previous) && previous.Amount == balance.Amount && previous.ReferenceDate == balance.ReferenceDate)
            {
                continue;
            }

            db.Balances.Add(new Balance { BankAccountId = accountId, BalanceType = type, Amount = balance.Amount, ReferenceDate = balance.ReferenceDate, FetchedAt = now });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Post-sync classification of account {AccountId} failed ({ExceptionType})")]
    private static partial void LogPostSyncFailed(ILogger logger, Guid accountId, string exceptionType);

    private static string? Cap(string? text, int max) => text is { } value && value.Length > max ? value[..max] : text;
}
