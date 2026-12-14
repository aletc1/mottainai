namespace Mottainai.Web.Application.Commands.Market;

/// <summary>
/// A stock's annual accounts (INV-4), newest year last. Money figures are in <c>Currency</c>: the accounts' own currency, or the page's display currency when every year could be converted at the
/// ECB rate of its period end (otherwise the accounts' own, and <c>Converted</c> is false). A null figure is "Sin datos", never zero. <c>Source</c> and <c>FetchedAt</c> say where and when; a source
/// of personal use (Yahoo) is flagged so the page can say so (<c>PersonalUse</c> is true when any year shown comes from one; each year also says its own source).
/// </summary>
public sealed record AnnualAccountsDto(
    string Currency,
    string AccountsCurrency,
    bool Converted,
    IReadOnlyList<AnnualYearDto> Years,
    string Source,
    DateTimeOffset FetchedAt,
    bool PersonalUse);
