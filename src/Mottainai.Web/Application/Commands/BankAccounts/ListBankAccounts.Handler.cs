using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Commands.BankConnections;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.BankAccounts;

public sealed class ListBankAccountsHandler(IAppDbContext db, IUserAccountStore users, TimeProvider clock) : IRequestHandler<ListBankAccounts, ValueTask<IReadOnlyList<BankAccountDto>>>
{
    /// <summary>Which balance to show first. A bank sends several; the cleared balance is what the banking app shows as "the balance".</summary>
    private static readonly string[] Preference = ["CLBD", "ITBD", "ITAV", "XPCD", "OTHR"];

    /// <summary>What an imported card shows where a connected account shows its connection status.</summary>
    public const string ImportedStatus = "Imported";

    public async ValueTask<IReadOnlyList<BankAccountDto>> Handle(ListBankAccounts request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var accounts = await db.BankAccounts.OrderBy(a => a.CreatedAt).ToListAsync(cancellationToken);
        var ids = accounts.Select(a => a.Id).ToList();
        var holders = await db.BankAccountHolders.Where(h => ids.Contains(h.BankAccountId)).ToListAsync(cancellationToken);
        var connections = await db.BankConnections.ToDictionaryAsync(c => c.Id, cancellationToken);
        var people = (await users.GetUsersAsync(holders.Select(h => h.UserId).Concat(connections.Values.Select(c => c.OwnerUserId)).Distinct().ToList(), cancellationToken)).ToDictionary(u => u.Id);

        // The latest snapshot of each balance type.
        var balances = await db.Balances
            .Where(b => ids.Contains(b.BankAccountId) && b.FetchedAt == db.Balances.Where(x => x.BankAccountId == b.BankAccountId && x.BalanceType == b.BalanceType).Max(x => x.FetchedAt))
            .ToListAsync(cancellationToken);
        var lastImports = await db.SyncRunAccounts
            .Where(r => r.Status == SyncRunStatus.Succeeded && r.FinishedAt != null)
            .GroupBy(r => r.BankAccountId)
            .Select(g => new { AccountId = g.Key, At = g.Max(r => r.FinishedAt) })
            .ToDictionaryAsync(x => x.AccountId, x => x.At, cancellationToken);

        return accounts
            .Select(a =>
            {
                // An imported card has no connection of its own: it is listed under the bank of the account that pays it.
                var imported = a.BankConnectionId is null;
                var payer = imported ? accounts.FirstOrDefault(x => x.Id == a.SettlementAccountId) : a;
                var connection = payer?.BankConnectionId is { } connectionId ? connections.GetValueOrDefault(connectionId) : null;
                var mine = balances.Where(b => b.BankAccountId == a.Id).Select(ToDto).OrderBy(b => Rank(b.Type)).ThenBy(b => b.Type, StringComparer.Ordinal).ToList();

                return new BankAccountDto(
                    a.Id,
                    a.DisplayName,
                    a.Name,
                    a.Product,
                    a.IbanMasked?.Value,
                    a.Currency.Code,
                    a.Kind.ToString(),
                    a.IsActive,
                    holders.Where(h => h.BankAccountId == a.Id).Select(h => new AccountHolderDto(h.UserId, people.GetValueOrDefault(h.UserId)?.DisplayName, h.Share)).ToList(),
                    a.BankConnectionId,
                    connection?.AspspName ?? "",
                    imported ? ImportedStatus : connection?.StatusAt(now).ToString() ?? ConnectionStatus.Revoked.ToString(),
                    imported || connection is null ? null : people.GetValueOrDefault(connection.OwnerUserId)?.DisplayName,
                    lastImports.GetValueOrDefault(a.Id),
                    mine.FirstOrDefault(),
                    mine);
            })
            .ToList();
    }

    private static AccountBalanceDto ToDto(Balance b) => new(b.BalanceType, b.Amount.Amount, b.Amount.Currency.Code, b.ReferenceDate, b.FetchedAt);

    private static int Rank(string type)
    {
        var index = Array.IndexOf(Preference, type);

        return index < 0 ? Preference.Length : index;
    }
}
