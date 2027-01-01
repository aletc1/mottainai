using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Cards;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Cards;

public sealed class UpdateCardHandler(IAppDbContext db, CardChargeLinker linker, ICurrentUser current, TimeProvider clock) : IRequestHandler<UpdateCard, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(UpdateCard request, CancellationToken cancellationToken)
    {
        if (!CardRules.ValidName(request.Name) || !CardRules.ValidText(request.SettlementText)
            || request.PurchasesFrom is null != request.ChargesIgnoredFrom is null || request.PurchasesFrom > request.ChargesIgnoredFrom)
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-card-account");
        }

        var card = await db.BankAccounts.SingleOrDefaultAsync(a => a.Id == request.CardId && a.BankConnectionId == null, cancellationToken);
        if (card is null)
        {
            return Result.Fail(ErrorKind.NotFound, "card-account-not-found");
        }

        if (await CardRules.TextTakenAsync(db, card.SettlementAccountId, request.SettlementText, card.Id, cancellationToken))
        {
            return Result.Fail(ErrorKind.Conflict, "card-text-in-use");
        }

        card.DisplayName = request.Name.Trim();
        card.SettlementText = request.SettlementText.Trim();
        card.PurchasesFrom = request.PurchasesFrom;
        card.ChargesIgnoredFrom = request.ChargesIgnoredFrom;
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "bank_card.updated", clock.GetUtcNow(), nameof(BankAccount), card.Id.ToString(), new { }));
        await db.SaveChangesAsync(cancellationToken);
        await linker.LinkAsync(card.SettlementAccountId, cancellationToken);

        return Result.Ok();
    }
}
