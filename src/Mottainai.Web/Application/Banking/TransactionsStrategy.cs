namespace Mottainai.Web.Application.Banking;

/// <summary>
/// <c>Default</c> uses the dates given. <c>Longest</c> asks the bank for its deepest history and ignores <c>date_to</c>; it is not reliable on every bank
/// (see <see cref="AspspTraits.LongestStrategyIsReliable"/>).
/// </summary>
public enum TransactionsStrategy
{
    Default,
    Longest,
}
