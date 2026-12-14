namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>A company's standing in a list at a run: whether it is in focus, since when, for how many consecutive runs and how many times it has entered.</summary>
public sealed record FocusStanding(bool InFocus, DateTimeOffset? Since, int ConsecutiveRuns, int TimesEntered);
