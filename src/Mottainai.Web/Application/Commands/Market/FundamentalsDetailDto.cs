namespace Mottainai.Web.Application.Commands.Market;

/// <summary>
/// What <see cref="GetFundamentals"/> returns. <c>Accounts</c> is null when nothing is stored (not fetched yet, the source has none, or the personal-use source is off); <c>Notices</c> then say why
/// as technical codes. The snapshot figures are the source's own, in its stated currencies, with the time they were read.
/// </summary>
public sealed record FundamentalsDetailDto(
    string Key,
    string Name,
    AnnualAccountsDto? Accounts,
    FundamentalsSnapshotDto? Snapshot,
    string? SectorKey,
    string? IndustryKey,
    string? ClassificationOrigin,
    IReadOnlyList<string> Notices);
