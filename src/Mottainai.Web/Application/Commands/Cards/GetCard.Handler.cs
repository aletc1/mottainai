using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Cards;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Cards;

public sealed class GetCardHandler(IAppDbContext db) : IRequestHandler<GetCard, ValueTask<Result<CardDto>>>
{
    public async ValueTask<Result<CardDto>> Handle(GetCard request, CancellationToken cancellationToken)
    {
        var card = await db.BankAccounts.SingleOrDefaultAsync(a => a.Id == request.CardId && a.BankConnectionId == null, cancellationToken);
        if (card is null)
        {
            return Result.Fail<CardDto>(ErrorKind.NotFound, "card-account-not-found");
        }

        var purchases = await CardReconciliation.PurchasesAsync(db, card.Id, cancellationToken);
        var charges = await CardReconciliation.ChargesAsync(db, card, cancellationToken);

        return Result.Ok(new CardDto(
            card.Id,
            card.DisplayName ?? "",
            card.SettlementAccountId,
            card.SettlementText ?? "",
            card.PurchasesFrom,
            card.ChargesIgnoredFrom,
            card.Currency.Code,
            purchases.Count,
            purchases.Count == 0 ? null : purchases.Min(p => p.Date),
            purchases.Count == 0 ? null : purchases.Max(p => p.Date),
            [.. CardReconciliation.Ignored(card, charges, purchases).Reverse().Select(CardRules.ToDto)]));
    }
}
