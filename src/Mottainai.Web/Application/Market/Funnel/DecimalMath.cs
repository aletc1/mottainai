namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// Decimal arithmetic the funnel needs beyond what <see cref="decimal"/> has: roots and integer powers. Newton iterations on decimals, never <c>Math.Pow</c>, so the same inputs give the same
/// digits on every machine (a floating-point power can differ in the last bit between platforms, and a score is compared exactly).
/// </summary>
public static class DecimalMath
{
    private const int MaxIterations = 60;

    private const decimal Tolerance = 0.000000000000000000000001m;

    /// <summary>The n-th root of a positive number (n ≥ 1), or null for a number that is not positive.</summary>
    public static decimal? Root(decimal x, int n)
    {
        if (n < 1 || x <= 0)
        {
            return null;
        }

        if (n == 1 || x == 1m)
        {
            return x;
        }

        try
        {
            // Only the starting point is floating point; the iteration that follows is decimal and converges to the same digits from any near start.
            var guess = (decimal)Math.Pow((double)x, 1.0 / n);
            if (guess <= 0)
            {
                guess = 1m;
            }

            for (var i = 0; i < MaxIterations; i++)
            {
                var power = IntPow(guess, n - 1);
                var next = ((n - 1) * guess + x / power) / n;
                var done = Math.Abs(next - guess) <= Tolerance;
                guess = next;
                if (done)
                {
                    break;
                }
            }

            return Math.Round(guess, 14, MidpointRounding.AwayFromZero);
        }
        catch (Exception ex) when (ex is OverflowException or DivideByZeroException)
        {
            return null;
        }
    }

    public static decimal? Sqrt(decimal x) => x == 0 ? 0m : Root(x, 2);

    /// <summary>x to a non-negative integer power by repeated multiplication (it throws on overflow: see <see cref="TryIntPow"/>).</summary>
    public static decimal IntPow(decimal x, int n)
    {
        var result = 1m;
        for (var i = 0; i < n; i++)
        {
            result *= x;
        }

        return result;
    }

    /// <summary>The same, but null instead of an overflow.</summary>
    public static decimal? TryIntPow(decimal x, int n)
    {
        try
        {
            return IntPow(x, n);
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    /// <summary>Linear-interpolation percentile (the "type 7" definition) of an already sorted, non-empty series; <paramref name="p"/> is in [0, 1].</summary>
    public static decimal Quantile(IReadOnlyList<decimal> sorted, decimal p)
    {
        if (sorted.Count == 1)
        {
            return sorted[0];
        }

        var position = (sorted.Count - 1) * p;
        var lower = (int)Math.Floor(position);
        var upper = Math.Min(lower + 1, sorted.Count - 1);
        var fraction = position - lower;

        return sorted[lower] + (sorted[upper] - sorted[lower]) * fraction;
    }
}
