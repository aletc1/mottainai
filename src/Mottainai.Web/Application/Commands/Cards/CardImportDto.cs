namespace Mottainai.Web.Application.Commands.Cards;

/// <summary>
/// What a statement would add (a preview) or added. <paramref name="Skipped"/> are the rows before <paramref name="PurchasesFrom"/>, whose bill still counts. <paramref name="BillFound"/> is false when no charge of the paying account carries the card's text: the
/// purchases would then count on top of the bill. <paramref name="Fits"/> is false when
/// the card has bills and the movements explain none: perhaps the file is of another card.
/// </summary>
public sealed record CardImportDto(
    int Rows,
    int New,
    int AlreadyPresent,
    int Skipped,
    DateOnly FirstDate,
    DateOnly LastDate,
    decimal Purchases,
    decimal Refunds,
    DateOnly PurchasesFrom,
    DateOnly ChargesIgnoredFrom,
    bool BillFound,
    bool Fits,
    IReadOnlyList<CardChargeDto> Charges,
    bool Saved);
