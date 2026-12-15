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
    public const int SecPhaseId = 7110;
    public const int SecStoppedId = 7111;
    public const int SecNotConfiguredId = 7112;
    public const int SecCompanyFailedId = 7113;
    public const int EsefPhaseId = 7114;
    public const int EsefStoppedId = 7115;
    public const int EsefReportFailedId = 7116;
    public const int WikidataPhaseId = 7117;
    public const int WikidataBatchFailedId = 7118;
    public const int ChecksPublishedId = 7119;
    public const int ChecksRefusedId = 7120;
    public const int ChecksWarmupId = 7121;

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

    [LoggerMessage(EventId = SecPhaseId, EventName = "SecPhase", Level = LogLevel.Information, Message = "SEC run {RunId}, phase {Phase}: {Total} considered, {Ok} done, {Failed} failed")]
    public static partial void SecPhase(this ILogger logger, Guid runId, string phase, int total, int ok, int failed);

    [LoggerMessage(EventId = SecStoppedId, EventName = "SecStopped", Level = LogLevel.Warning, Message = "SEC run {RunId} stopped in phase {Phase}: {Code}")]
    public static partial void SecStopped(this ILogger logger, Guid runId, string phase, string code);

    [LoggerMessage(EventId = SecNotConfiguredId, EventName = "SecNotConfigured", Level = LogLevel.Warning, Message = "SEC run {RunId} did nothing: the SEC contact is not configured")]
    public static partial void SecNotConfigured(this ILogger logger, Guid runId);

    [LoggerMessage(EventId = SecCompanyFailedId, EventName = "SecCompanyFailed", Level = LogLevel.Warning, Message = "A company of the SEC pass could not be stored: {Code}")]
    public static partial void SecCompanyFailed(this ILogger logger, string code);

    [LoggerMessage(EventId = EsefPhaseId, EventName = "EsefPhase", Level = LogLevel.Information, Message = "ESEF run {RunId}, phase {Phase}: {Total} considered, {Ok} done, {Failed} failed")]
    public static partial void EsefPhase(this ILogger logger, Guid runId, string phase, int total, int ok, int failed);

    [LoggerMessage(EventId = EsefStoppedId, EventName = "EsefStopped", Level = LogLevel.Warning, Message = "ESEF run {RunId} stopped in phase {Phase}: {Code}")]
    public static partial void EsefStopped(this ILogger logger, Guid runId, string phase, string code);

    [LoggerMessage(EventId = EsefReportFailedId, EventName = "EsefReportFailed", Level = LogLevel.Warning, Message = "A report of the ESEF pass could not be read or stored: {Code}")]
    public static partial void EsefReportFailed(this ILogger logger, string code);

    [LoggerMessage(EventId = WikidataPhaseId, EventName = "WikidataPhase", Level = LogLevel.Information, Message = "Wikidata run {RunId}: {Total} stocks considered, {Ok} classified, {Failed} batches failed")]
    public static partial void WikidataPhase(this ILogger logger, Guid runId, int total, int ok, int failed);

    [LoggerMessage(EventId = WikidataBatchFailedId, EventName = "WikidataBatchFailed", Level = LogLevel.Warning, Message = "A batch of the Wikidata pass failed: {Code}")]
    public static partial void WikidataBatchFailed(this ILogger logger, string code);

    [LoggerMessage(EventId = ChecksPublishedId, EventName = "ChecksPublished", Level = LogLevel.Information, Message = "Checks run {RunId} published: {Evaluated} stocks, {Changed} level changes, parameters version {ParamsVersion}, {DurationMs} ms")]
    public static partial void ChecksPublished(this ILogger logger, Guid runId, int evaluated, int changed, int paramsVersion, int durationMs);

    [LoggerMessage(EventId = ChecksRefusedId, EventName = "ChecksRefused", Level = LogLevel.Warning, Message = "Checks {Scope} not computed: {Code}")]
    public static partial void ChecksRefused(this ILogger logger, string scope, string code);

    [LoggerMessage(EventId = ChecksWarmupId, EventName = "ChecksWarmup", Level = LogLevel.Information, Message = "History warm-up for the checks: {Total} stocks considered, {Ok} loaded, {Failed} failed")]
    public static partial void ChecksWarmup(this ILogger logger, int total, int ok, int failed);
}
