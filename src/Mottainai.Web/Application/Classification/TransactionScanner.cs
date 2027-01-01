using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// Reads movements for the engine in chunks, by key, so 50,000 of them never sit in memory as entities: only the columns the conditions look at are fetched (never the raw bank payload), and
/// the tags of each chunk with one query.
/// </summary>
public sealed class TransactionScanner(IAppDbContext db)
{
    public const int ChunkSize = 5000;

    /// <summary>The movements that count and that rules classify: booked and pending. A pending movement a booked one replaced, or that was cancelled, is never touched.</summary>
    public static IQueryable<Transaction> Classifiable(IQueryable<Transaction> source) =>
        source.Where(t => t.Status == TransactionStatus.Booked || t.Status == TransactionStatus.Pending);

    public async IAsyncEnumerable<IReadOnlyList<ScanRow>> ScanAsync(IQueryable<Transaction> source, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var cards = (await db.BankAccounts.Where(a => a.BankConnectionId == null).Select(a => a.Id).ToListAsync(cancellationToken)).ToHashSet();
        Guid? last = null;
        while (true)
        {
            var page = last is { } after ? source.Where(t => t.Id.CompareTo(after) > 0) : source;
            var rows = await page
                .OrderBy(t => t.Id)
                .Take(ChunkSize)
                .Select(t => new
                {
                    t.Id,
                    t.Status,
                    t.BankAccountId,
                    t.BookingDate,
                    Amount = t.Amount.Amount,
                    Currency = t.Amount.Currency,
                    t.MovementType,
                    t.CounterpartyIbanHash,
                    t.Mcc,
                    t.Description,
                    t.CounterpartyName,
                    t.BankTxCode,
                    t.BankTxSubCode,
                    t.CategoryId,
                    t.ClassificationSource,
                    t.RuleId,
                    t.ManualLocked,
                    t.ChangeSetId,
                    t.CardAccountId,
                })
                .AsNoTracking()
                .ToListAsync(cancellationToken);
            if (rows.Count == 0)
            {
                yield break;
            }

            var ids = rows.Select(r => r.Id).ToList();
            var tags = (await db.TransactionTags.Where(tt => ids.Contains(tt.TransactionId)).AsNoTracking().ToListAsync(cancellationToken))
                .GroupBy(tt => tt.TransactionId)
                .ToDictionary(g => g.Key, g => g.Select(tt => new TagState(tt.TagId, tt.Source, tt.RuleId)).OrderBy(t => t.TagId).ToList());

            yield return
            [
                .. rows.Select(r => new ScanRow(
                    new RuleInput
                    {
                        Id = r.Id,
                        AccountId = r.BankAccountId,
                        BookingDate = r.BookingDate,
                        Amount = r.Amount,
                        Currency = r.Currency.Code,
                        MovementType = r.MovementType,
                        CounterpartyIbanHash = r.CounterpartyIbanHash,
                        Mcc = r.Mcc,
                        NormalizedDescription = TextNormalizer.Normalize(r.Description),
                        NormalizedCounterparty = TextNormalizer.Normalize(r.CounterpartyName),
                        NormalizedBankTxCode = TextNormalizer.Normalize(r.BankTxCode),
                        NormalizedBankTxSubCode = TextNormalizer.Normalize(r.BankTxSubCode),
                    },
                    new ClassificationState(r.CategoryId, r.MovementType, r.ClassificationSource, r.RuleId, r.ManualLocked, tags.GetValueOrDefault(r.Id) ?? [], r.ChangeSetId), r.Status == TransactionStatus.Booked, r.CardAccountId is null && !cards.Contains(r.BankAccountId))),
            ];

            last = rows[^1].Id;
        }
    }
}
