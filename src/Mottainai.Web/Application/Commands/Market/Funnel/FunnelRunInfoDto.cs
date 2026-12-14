namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>The run an answer is from: its date, and the version of the parameters it ran with (a new one whenever they changed).</summary>
public sealed record FunnelRunInfoDto(Guid Id, DateTimeOffset AsOf, int ParamsVersion, string ParamsHash);
