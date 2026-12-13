namespace Mottainai.Web.Application.Commands.Market;

/// <summary>A daily bar is at 00:00 UTC of its date; an intraday bar is at its own minute.</summary>
public sealed record HistoryPointDto(DateTimeOffset At, decimal Value);
