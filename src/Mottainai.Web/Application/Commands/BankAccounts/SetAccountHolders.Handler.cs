using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Accounts;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.BankAccounts;

public sealed class SetAccountHolderHandler(IAppDbContext db) : IRequestHandler<SetAccountHolders, ValueTask>
{
    public async ValueTask Handle(SetAccountHolders request, CancellationToken cancellationToken)
    {
        HolderShares.Validate(request.Holders.Select(h => (h.UserId, h.Share)).ToList());

        // The query filter limits this to the tenant of the current scope, so another tenant's account is simply not found.
        if (!await db.BankAccounts.AnyAsync(a => a.Id == request.BankAccountId, cancellationToken))
        {
            throw new KeyNotFoundException("Bank account not found.");
        }

        var current = await db.BankAccountHolders.Where(h => h.BankAccountId == request.BankAccountId).ToListAsync(cancellationToken);
        db.BankAccountHolders.RemoveRange(current);
        db.BankAccountHolders.AddRange(request.Holders.Select(h => new BankAccountHolder { BankAccountId = request.BankAccountId, UserId = h.UserId, Share = h.Share }));

        // A holder who is not a member of this tenant is rejected by the composite foreign key.
        await db.SaveChangesAsync(cancellationToken);
    }
}
