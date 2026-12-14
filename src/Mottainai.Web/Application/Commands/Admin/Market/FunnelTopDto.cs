namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>The top of a region's list in the selected run.</summary>
public sealed record FunnelTopDto(string Region, IReadOnlyList<FunnelTopItemDto> Items);
