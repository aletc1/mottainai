namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// A European register of annual reports in ESEF (INV-5 part B; filings.xbrl.org today, the ESAP behind the same interface later): its index of reports and the figures and notes of one report. Only the
/// scheduled run calls it, never a person's request. Failures are <see cref="MarketSourceException"/>s with a technical code.
/// </summary>
public interface IEuropeanFilingsSource
{
    /// <summary>
    /// A page of the index in ascending order of the day the register added each report, from <paramref name="since"/> (inclusive: the cursor's own report comes back and is recognised by its id) or
    /// from the beginning. <c>pageNumber</c> (one-based) is only used to read on through a crowd of reports added in one instant, which a single page cannot hold. Walking forward from the newest day already taken reads only what is new, and a walk the time budget cut resumes where it stopped.
    /// </summary>
    Task<EsefIndexPage> GetIndexAsync(DateTimeOffset? since, int pageSize, int pageNumber, CancellationToken cancellationToken);

    /// <summary>
    /// Reads one report's xBRL-JSON with a forward-only reader: only the facts of the concepts <paramref name="map"/> names (and the notes in <see cref="EsefNotes"/> when <paramref name="withNotes"/>) are kept,
    /// stamped with <paramref name="report"/>. Null when the register no longer has the file. A report larger than the configured ceiling fails with <c>too-large</c>.
    /// </summary>
    Task<EsefReportRead?> ReadReportAsync(string jsonUrl, ConceptMap map, EsefReportRef report, bool withNotes, CancellationToken cancellationToken);
}
