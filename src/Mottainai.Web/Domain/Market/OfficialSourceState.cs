namespace Mottainai.Web.Domain.Market;

/// <summary>What a bulk official source has done so far (INV-5), so a nightly run can tell whether a full read, a weekly pass or nothing is due.</summary>
public sealed class OfficialSourceState
{
    public required string Source { get; set; }

    /// <summary>The last time the whole bulk file was read (the bootstrap, then the quarterly reconciliation).</summary>
    public DateTimeOffset? BulkReadAt { get; set; }

    /// <summary>When the bulk pass in progress began (null when none is): a pass the time budget cut short resumes, skipping the companies already read since this moment.</summary>
    public DateTimeOffset? BulkStartedAt { get; set; }

    /// <summary>The last day whose daily index was read for the weekly pass.</summary>
    public DateOnly? IndexThrough { get; set; }

    /// <summary>
    /// The newest <c>date_added</c> of the reports already taken from a register's index (ESEF): the index is read in ascending order from here, so an interrupted first walk resumes and a later
    /// pass reads only what was added since.
    /// </summary>
    public DateTimeOffset? IndexCursorAt { get; set; }

    public DateTimeOffset? TickersAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
