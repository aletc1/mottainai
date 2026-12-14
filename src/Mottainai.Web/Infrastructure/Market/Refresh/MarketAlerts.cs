namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>The log events the market refresh raises, with stable ids. Ids, kinds, venues, source names, counts and technical codes only: never a symbol list, a price or an exception message.</summary>
public static partial class MarketAlerts
{
    public const int RunFailedId = 7101;
    public const int SourceDownId = 7102;
    public const int SourceRecoveredId = 7103;
    public const int FundamentalsPhaseId = 7106;
    public const int FundamentalsStoppedId = 7107;
    public const int FunnelPublishedId = 7108;
    public const int FunnelRefusedId = 7109;

    [LoggerMessage(EventId = RunFailedId, EventName = "MarketRunFailed", Level = LogLevel.Error, Message = "Market run {RunId} ({Kind} {Scope}) failed: {Code}")]
    public static partial void RunFailed(this ILogger logger, Guid runId, string kind, string scope, string code);

    [LoggerMessage(EventId = SourceDownId, EventName = "MarketSourceDown", Level = LogLevel.Warning, Message = "Market source {Source} has failed {ConsecutiveFailures} calls in a row ({Code})")]
    public static partial void SourceDown(this ILogger logger, string source, int consecutiveFailures, string? code);

    [LoggerMessage(EventId = SourceRecoveredId, EventName = "MarketSourceRecovered", Level = LogLevel.Information, Message = "Market source {Source} answers again")]
    public static partial void SourceRecovered(this ILogger logger, string source);

    [LoggerMessage(EventId = FundamentalsPhaseId, EventName = "FundamentalsPhase", Level = LogLevel.Information, Message = "Fundamentals run {RunId}, phase {Phase}: {Total} considered, {Ok} done, {Failed} failed")]
    public static partial void FundamentalsPhase(this ILogger logger, Guid runId, string phase, int total, int ok, int failed);

    [LoggerMessage(EventId = FundamentalsStoppedId, EventName = "FundamentalsStopped", Level = LogLevel.Warning, Message = "Fundamentals run {RunId} stopped in phase {Phase}: {Code}")]
    public static partial void FundamentalsStopped(this ILogger logger, Guid runId, string phase, string code);

    [LoggerMessage(EventId = FunnelPublishedId, EventName = "FunnelPublished", Level = LogLevel.Information, Message = "Funnel run {RunId} published: {Evaluated} evaluated, {Scored} scored, {Movements} movements, parameters version {ParamsVersion}, {DurationMs} ms")]
    public static partial void FunnelPublished(this ILogger logger, Guid runId, int evaluated, int scored, int movements, int paramsVersion, int durationMs);

    [LoggerMessage(EventId = FunnelRefusedId, EventName = "FunnelRefused", Level = LogLevel.Warning, Message = "Funnel run {RunId} not published: {Code}")]
    public static partial void FunnelRefused(this ILogger logger, Guid runId, string code);
}
