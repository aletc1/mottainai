namespace Mottainai.Web.Application.Market;

/// <summary>Recomputes the warning checks of one stock from what is stored, when something it reads has just changed (new daily history). It never calls a source and never throws: a failure is logged as a code.</summary>
public interface ICheckRecomputer
{
    Task RecomputeAsync(Guid instrumentId, CancellationToken cancellationToken);
}
