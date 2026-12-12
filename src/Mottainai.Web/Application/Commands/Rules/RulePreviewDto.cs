using Mottainai.Web.Application.Classification;

namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>
/// What a rule would do to the history, without doing it: how many movements it matches and their total per currency, how many of those a person locked (a rule never changes those), how many
/// movements would change in all (a movement the rule no longer matches falls back to the next rule), the diff per category and a sample. <c>Errors</c> non-empty means the rule is not valid
/// and nothing else is filled. <c>ExceedsLimit</c> says the change would be too large to apply as one change set.
/// </summary>
public sealed record RulePreviewDto(
    IReadOnlyList<RuleError> Errors,
    int Scanned,
    int Matched,
    int LockedMatched,
    IReadOnlyList<CurrencyTotalDto> MatchedTotals,
    int Changed,
    bool ExceedsLimit,
    ChangeSetSummary? Diff,
    IReadOnlyList<PreviewItemDto> Sample);
