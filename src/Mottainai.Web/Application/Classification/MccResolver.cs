using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Classification;

/// <summary>The MCC map for one family: a merchant category code gives the family's category with the key the narrowest range names (an archived or missing category gives nothing).</summary>
public sealed class MccResolver
{
    private readonly IReadOnlyList<MccRange> _ranges;
    private readonly IReadOnlyDictionary<string, Guid> _categoryByKey;

    public MccResolver(IEnumerable<MccRange> ranges, IReadOnlyDictionary<string, Guid> activeCategoryByKey)
    {
        _ranges = [.. ranges.OrderBy(r => r.MccTo - r.MccFrom)];
        _categoryByKey = activeCategoryByKey;
    }

    public static MccResolver Empty { get; } = new([], new Dictionary<string, Guid>());

    public Guid? Resolve(string? mcc)
    {
        if (mcc is null || !short.TryParse(mcc, out var code))
        {
            return null;
        }

        var range = _ranges.FirstOrDefault(r => r.MccFrom <= code && code <= r.MccTo);

        return range is not null && _categoryByKey.TryGetValue(range.CategoryKey, out var id) ? id : null;
    }
}
