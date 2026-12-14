namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>A published run in the list of runs.</summary>
public sealed record FunnelRunDto(Guid Id, DateTimeOffset AsOf, int ParamsVersion, int Evaluated, int Scored);
