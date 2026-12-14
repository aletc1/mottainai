namespace Mottainai.Web.Application.Market.Official;

/// <summary>A figure and the concepts that can carry it. <c>Period</c> is <c>duration</c>, <c>instant</c> or <c>latest</c> (the latest value stated, at any date); <c>Unit</c> says what kind of value it is.</summary>
public sealed record ConceptFigure(string Figure, string Period, string Unit, IReadOnlyList<ConceptCandidate> Candidates)
{
    public bool IsFlow => Period == "duration";

    public bool IsInstant => Period == "instant";

    public bool IsLatest => Period == "latest";

    public bool IsShares => Unit == "shares";

    public bool IsPerShare => Unit.EndsWith("/shares", StringComparison.Ordinal);
}
