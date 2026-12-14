namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>What one phase of the fundamentals run did, in counts. <c>StoppedBy</c> is the technical code that ended it early (a source refusing, the personal-use switch), or null.</summary>
public sealed record PhaseResult(int Total, int Ok, int Failed, string? StoppedBy = null)
{
    public static PhaseResult Empty { get; } = new(0, 0, 0);
}
