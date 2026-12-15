namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// A page of the index in the order the reports were added, oldest first, and how many reports match in all. <see cref="RawCount"/>, <see cref="OldestAddedAt"/> and <see cref="NewestAddedAt"/> describe the
/// page as the register sent it, before any report the reader could not use was left out: whether a page is the last one and where the cursor goes must not depend on what was dropped.
/// </summary>
public sealed record EsefIndexPage(IReadOnlyList<EsefIndexEntry> Entries, int Total)
{
    public int? RawCount { get; init; }

    public DateTimeOffset? OldestAddedAt { get; init; }

    public DateTimeOffset? NewestAddedAt { get; init; }
}
