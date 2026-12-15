namespace Mottainai.Web.Application.Market.Checks;

/// <summary>The nine criteria of one stock. The four counts always add up to nine: a criterion that cannot be judged is without data, never met.</summary>
public sealed record InitialScreenResult(IReadOnlyList<ScreenLine> Lines)
{
    public int Met => Lines.Count(l => l.Outcome == ScreenOutcome.Met);

    public int NotMet => Lines.Count(l => l.Outcome == ScreenOutcome.NotMet);

    public int NoData => Lines.Count(l => l.Outcome == ScreenOutcome.NoData);

    public int NotApplicable => Lines.Count(l => l.Outcome == ScreenOutcome.NotApplicable);
}
