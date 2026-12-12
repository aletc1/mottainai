using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Accounts;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.BankAccounts;

public sealed class SetAccountHoldersHandler(IAppDbContext db) : IRequestHandler<SetAccountHolders, ValueTask>
{
    public async ValueTask Handle(SetAccountHolders request, CancellationToken cancellationToken)
    {
        HolderShares.Validate(request.Holders.Select(h => (h.UserId, h.Share)).ToList());

        // The query filter limits this to the tenant of the current scope, so another tenant's account is simply not found.
        if (!await db.BankAccounts.AnyAsync(a => a.Id == request.BankAccountId, cancellationToken))
        {
            throw new KeyNotFoundException("Bank account not found.");
        }

        var userIds = request.Holders.Select(h => h.UserId).ToList();
        if (await db.TenantMembers.CountAsync(m => userIds.Contains(m.UserId), cancellationToken) != userIds.Count)
        {
            throw new ArgumentException("A holder is not a member of this tenant.", nameof(request));
        }

        var current = await db.BankAccountHolders.Where(h => h.BankAccountId == request.BankAccountId).ToListAsync(cancellationToken);
        db.BankAccountHolders.RemoveRange(current);
        db.BankAccountHolders.AddRange(request.Holders.Select(h => new BankAccountHolder { BankAccountId = request.BankAccountId, UserId = h.UserId, Share = h.Share }));

        // The composite foreign key (tenant_id, user_id) is the second net behind the membership check above.
        await db.SaveChangesAsync(cancellationToken);
    }
}
