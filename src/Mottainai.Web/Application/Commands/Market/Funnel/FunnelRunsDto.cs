namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>The published runs (newest first), the latest attempt (which may have failed and so published nothing) and the indexes that have members (none until something writes <c>index_memberships</c>).</summary>
public sealed record FunnelRunsDto(IReadOnlyList<FunnelRunDto> Runs, FunnelAttemptDto? LastAttempt, IReadOnlyList<string> IndexKeys);
