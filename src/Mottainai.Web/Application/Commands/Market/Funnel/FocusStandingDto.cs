namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>"In focus since", the runs in a row and the times it has entered, in the global list or in a region's.</summary>
public sealed record FocusStandingDto(bool InFocus, DateTimeOffset? Since, int ConsecutiveRuns, int TimesEntered);
