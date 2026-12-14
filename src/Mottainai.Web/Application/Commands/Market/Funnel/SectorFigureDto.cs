namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>One figure of the comparison: the company's value, the sector's median and quartiles, and how many companies have it.</summary>
public sealed record SectorFigureDto(string Name, decimal? Value, decimal? Median, decimal? Lower, decimal? Upper, int Count);
