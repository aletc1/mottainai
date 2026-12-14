namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// Percentile ranks of a set of values, 0 (worst) to 100 (best): the share of the others that are worse, counting half of the ties (the mid-rank), so equal values get equal ranks and a set of one is 50.
/// A set built once answers each query by binary search.
/// </summary>
public sealed class PercentileRanker
{
    private readonly decimal[] _sorted;
    private readonly bool _higherIsBetter;

    public PercentileRanker(IEnumerable<decimal> values, bool higherIsBetter)
    {
        _sorted = [.. values.Order()];
        _higherIsBetter = higherIsBetter;
    }

    public int Count => _sorted.Length;

    /// <summary>The rank of a value that is one of the set's.</summary>
    public decimal Rank(decimal value)
    {
        if (_sorted.Length <= 1)
        {
            return 50m;
        }

        var below = LowerBound(value);
        var through = UpperBound(value);
        var ties = through - below;
        var worse = _higherIsBetter ? below : _sorted.Length - through;

        return (worse + (ties - 1) / 2m) / (_sorted.Length - 1) * 100m;
    }

    private int LowerBound(decimal value)
    {
        int low = 0, high = _sorted.Length;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (_sorted[mid] < value)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        return low;
    }

    private int UpperBound(decimal value)
    {
        int low = 0, high = _sorted.Length;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (_sorted[mid] <= value)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        return low;
    }
}
