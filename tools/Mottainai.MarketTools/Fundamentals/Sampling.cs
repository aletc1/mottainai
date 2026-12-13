namespace Mottainai.MarketTools.Fundamentals;

/// <summary>A sample is only worth reporting if it can be drawn again: a fixed seed and a stable order.</summary>
internal static class Sampling
{
    public const int Seed = 20261213;

    public static List<T> Draw<T>(IEnumerable<T> population, int size, Func<T, string> key)
    {
        var random = new Random(Seed);

        return [.. population.OrderBy(key, StringComparer.Ordinal).OrderBy(_ => random.Next()).Take(size)];
    }

    /// <summary>Up to <paramref name="size"/> items spread over the groups (round robin from each group's seeded shuffle), so a small country is not drowned out.</summary>
    public static List<T> Stratified<T>(IEnumerable<T> population, int size, Func<T, string> group, Func<T, string> key)
    {
        var random = new Random(Seed);
        var queues = population.GroupBy(group).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new Queue<T>(g.OrderBy(key, StringComparer.Ordinal).OrderBy(_ => random.Next()))).ToList();
        var result = new List<T>();
        while (result.Count < size && queues.Any(q => q.Count > 0))
        {
            foreach (var queue in queues.Where(q => q.Count > 0))
            {
                if (result.Count < size)
                {
                    result.Add(queue.Dequeue());
                }
            }
        }

        return result;
    }
}
