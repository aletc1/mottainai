namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>The latest attempt to run the weekly screen: <c>Queued</c>, <c>Running</c>, <c>Succeeded</c> or <c>Failed</c>, and when. Only a status, never an error text: it tells a screen that failed from one that has not run yet.</summary>
public sealed record FunnelAttemptDto(string Status, DateTimeOffset At);
