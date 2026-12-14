namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>What changed in a list between the run and the one before it (null for the first run, when everything is an entry).</summary>
public sealed record FocusChangesDto(FunnelRunInfoDto Run, FunnelRunInfoDto? Previous, string Scope, IReadOnlyList<FocusMovementDto> Movements);
