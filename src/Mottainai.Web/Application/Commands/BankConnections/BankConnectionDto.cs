namespace Mottainai.Web.Application.Commands.BankConnections;

/// <summary>A connection as the family sees it. <paramref name="Status"/> is computed: <c>Active</c>, <c>Expiring</c> (14 days or fewer, <paramref name="DaysLeft"/>), <c>ExpiringSoon</c> (3 days or fewer), <c>RateLimited</c> (waiting until <paramref name="NextAttemptAt"/>), <c>Expired</c>, <c>Revoked</c> or <c>Error</c>.</summary>
public sealed record BankConnectionDto(
    Guid Id,
    string AspspName,
    string AspspCountry,
    string? PsuType,
    Guid OwnerUserId,
    string? OwnerName,
    Guid ConnectorId,
    string ConnectorName,
    string Status,
    int? DaysLeft,
    DateTimeOffset? ValidUntil,
    DateTimeOffset? LastSyncAt,
    string? LastErrorCode,
    int ConsecutiveFailures,
    DateTimeOffset? NextAttemptAt,
    int AccountCount,
    bool IsMine,
    bool CanRevoke,
    SyncRunSummaryDto? LatestRun);
