using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Cards;

/// <summary>
/// Reads a card statement and, when <paramref name="Save"/> is true, adds the movements the card does not have yet. The dates are the card's own, or what the person chose, or what the file
/// suggests, in that order. Importing the same or an overlapping file again adds nothing twice.
/// </summary>
public sealed record ImportCardStatement(Guid CardId, byte[] Content, DateOnly? PurchasesFrom, DateOnly? ChargesIgnoredFrom, bool Save) : IRequest<ImportCardStatement, ValueTask<Result<CardImportDto>>>
{
    // Financial data: a record prints every member by default.
    public override string ToString() => nameof(ImportCardStatement);
}
