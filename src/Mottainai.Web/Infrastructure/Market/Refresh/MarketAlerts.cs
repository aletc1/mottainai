namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>The log events the market refresh raises, with stable ids. Ids, kinds, venues, source names, counts and technical codes only: never a symbol list, a price or an exception message.</summary>
public static partial class MarketAlerts
{
    public const int RunFailedId = 7101;
    public const int SourceDownId = 7102;
    public const int SourceRecoveredId = 7103;

    [LoggerMessage(EventId = RunFailedId, EventName = "MarketRunFailed", Level = LogLevel.Error, Message = "Market run {RunId} ({Kind} {Scope}) failed: {Code}")]
    public static partial void RunFailed(this ILogger logger, Guid runId, string kind, string scope, string code);

    [LoggerMessage(EventId = SourceDownId, EventName = "MarketSourceDown", Level = LogLevel.Warning, Message = "Market source {Source} has failed {ConsecutiveFailures} calls in a row ({Code})")]
    public static partial void SourceDown(this ILogger logger, string source, int consecutiveFailures, string? code);

    [LoggerMessage(EventId = SourceRecoveredId, EventName = "MarketSourceRecovered", Level = LogLevel.Information, Message = "Market source {Source} answers again")]
    public static partial void SourceRecovered(this ILogger logger, string source);
}
