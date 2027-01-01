namespace Mottainai.Web.Application.Cards;

/// <summary>One line of a card statement, signed as the app signs money: a purchase is negative, a refund positive. The text is the bank's.</summary>
public sealed record CardStatementRow(DateOnly Date, string Concept, decimal Amount)
{
    // Financial data: a record prints every member by default.
    public override string ToString() => nameof(CardStatementRow);
}
