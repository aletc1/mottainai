namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>The funnel in /admin: the latest runs and the one selected (the latest when none is asked for).</summary>
public sealed record FunnelAdminDto(IReadOnlyList<FunnelAdminRunDto> Runs, FunnelAdminDetailDto? Detail);
