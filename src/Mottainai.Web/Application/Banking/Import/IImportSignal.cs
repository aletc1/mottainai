namespace Mottainai.Web.Application.Banking.Import;

/// <summary>
/// Wakes the import worker for a run that was just queued, and hands it the person's PSU context <b>in memory</b>: it holds an IP address, so it is never written to the database. A run
/// that is resumed later (after a restart) simply runs without it. Missing a wake-up only delays the run until the worker's next poll; the queue itself is the <c>sync_runs</c> table.
/// </summary>
public interface IImportSignal
{
    void Enqueue(Guid tenantId, Guid runId, PsuContext? psu);
}
