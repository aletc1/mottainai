namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>
/// What a platform administrator did to the global market data. The audit table is per family and these actions belong to none, so they go to the log: ids, kinds and technical codes only.
/// </summary>
public static partial class MarketAdminLog
{
    public const int RunQueuedId = 7104;
    public const int OverrideId = 7105;
    public const int CheckReferenceId = 7122;

    [LoggerMessage(EventId = RunQueuedId, EventName = "MarketAdminRunQueued", Level = LogLevel.Information, Message = "Administrator {UserId} queued a market run ({Kind} {Scope}): {Outcome}")]
    public static partial void RunQueued(this ILogger logger, Guid? userId, string kind, string scope, string outcome);

    [LoggerMessage(EventId = OverrideId, EventName = "MarketAdminOverride", Level = LogLevel.Information, Message = "Administrator {UserId} changed the {What} of instrument {InstrumentId}")]
    public static partial void Override(this ILogger logger, Guid? userId, string what, Guid instrumentId);

    [LoggerMessage(EventId = CheckReferenceId, EventName = "MarketAdminCheckReference", Level = LogLevel.Information, Message = "Administrator {UserId} set the risk-free reference of the checks ({ReferenceId})")]
    public static partial void CheckReference(this ILogger logger, Guid? userId, Guid referenceId);
}
