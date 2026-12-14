namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>A company's figures against its sector's in the same run (the median and the quartiles of the companies that have the figure).</summary>
public sealed record SectorComparisonDto(FunnelRunInfoDto Run, string Key, string? SectorKey, int Companies, string Level, IReadOnlyList<SectorFigureDto> Figures);
