namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>A list of the focus from one run: its scope, how many companies the scope has ranked, and the top of it (as many as the focus size, and for the global list no more than the cap per sector).</summary>
public sealed record FocusListDto(FunnelRunInfoDto Run, FunnelRunDataDto Data, string Scope, int Size, int MaxPerSector, int Ranked, IReadOnlyList<FocusItemDto> Items, int HiddenByFilter = 0);
