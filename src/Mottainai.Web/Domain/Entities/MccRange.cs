namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// Global reference data (not tenant-scoped): an ISO 18245 merchant category code range mapped to a category key. A single code is a
/// range of one; when ranges overlap, the narrowest wins.
/// </summary>
public sealed class MccRange
{
    public short MccFrom { get; init; }

    public short MccTo { get; init; }

    public required string CategoryKey { get; set; }
}
