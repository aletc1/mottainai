using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Cards;

public sealed class CreateCardHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<CreateCard, ValueTask<Result<Guid>>>
{
    public async ValueTask<Result<Guid>> Handle(CreateCard request, CancellationToken cancellationToken)
    {
        if (!CardRules.ValidName(request.Name) || !CardRules.ValidText(request.SettlementText))
        {
            return Result.Fail<Guid>(ErrorKind.Invalid, "invalid-card-account");
        }

        var payer = await db.BankAccounts.SingleOrDefaultAsync(a => a.Id == request.SettlementAccountId && a.BankConnectionId != null, cancellationToken);
        if (payer is null)
        {
            return Result.Fail<Guid>(ErrorKind.NotFound, "account-not-found");
        }

        // The statements read so far give amounts with no currency, in euros.
        if (payer.Currency.Code != "EUR")
        {
            return Result.Fail<Guid>(ErrorKind.Invalid, "invalid-card-account");
        }

        if (await CardRules.TextTakenAsync(db, payer.Id, request.SettlementText, exceptCardId: null, cancellationToken))
        {
            return Result.Fail<Guid>(ErrorKind.Conflict, "card-text-in-use");
        }

        var card = new BankAccount
        {
            TenantId = payer.TenantId,
            EbIdentificationHash = "",
            Currency = payer.Currency,
            Kind = AccountKind.Card,
            DisplayName = request.Name.Trim(),
            SettlementAccountId = payer.Id,
            SettlementText = request.SettlementText.Trim(),
        };
        card.EbIdentificationHash = "card:" + card.Id;
        db.BankAccounts.Add(card);

        // The card's spending is whoever's the account that pays it is.
        var holders = await db.BankAccountHolders.Where(h => h.BankAccountId == payer.Id).ToListAsync(cancellationToken);
        db.BankAccountHolders.AddRange(holders.Select(h => new BankAccountHolder { TenantId = payer.TenantId, BankAccountId = card.Id, UserId = h.UserId, Share = h.Share }));
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "bank_card.created", clock.GetUtcNow(), nameof(BankAccount), card.Id.ToString(), new { settlementAccountId = payer.Id }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok(card.Id);
    }
}
