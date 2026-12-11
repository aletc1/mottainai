namespace Mottainai.Web.Domain.ValueObjects;

/// <summary>
/// A decimal amount and its currency. The database column is <c>numeric(18,2)</c>, so an amount with more than two
/// decimals or more than 16 integer digits is rejected rather than silently rounded.
/// </summary>
public readonly record struct Money
{
    private const decimal Limit = 10_000_000_000_000_000m;

    public Money(decimal amount, Currency currency)
    {
        if (decimal.Round(amount, 2) != amount)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Money has at most two decimals.");
        }

        if (Math.Abs(amount) >= Limit)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Money does not fit numeric(18,2).");
        }

        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public Currency Currency { get; }

    public static Money operator +(Money left, Money right) => Combine(left, right, left.Amount + right.Amount);

    public static Money operator -(Money left, Money right) => Combine(left, right, left.Amount - right.Amount);

    public Money Negate() => new(-Amount, Currency);

    private static Money Combine(Money left, Money right, decimal amount)
    {
        if (left.Currency != right.Currency)
        {
            throw new InvalidOperationException("Money of different currencies cannot be combined.");
        }

        return new Money(amount, left.Currency);
    }
}
