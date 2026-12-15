namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>How many checks are at each level. Only counts: there is no overall grade.</summary>
public sealed record CheckCountsDto(int Alerts, int Warnings, int Ok, int Info, int NoData);
