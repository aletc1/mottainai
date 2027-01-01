using Mottainai.Web.Application.Banking.Sync;

namespace Mottainai.Web.Application.Cards;

/// <summary>A card's bill usually reaches the account after its purchases were imported: the sync that brings it links it (docs/credit-cards.md).</summary>
public sealed class CardSettlementStep(CardChargeLinker linker) : IPostSyncStep
{
    public async Task ApplyAsync(Guid accountId, IReadOnlyCollection<Guid> transactionIds, Guid? syncRunId, CancellationToken cancellationToken)
    {
        if (transactionIds.Count > 0)
        {
            await linker.LinkAsync(accountId, cancellationToken);
        }
    }
}
