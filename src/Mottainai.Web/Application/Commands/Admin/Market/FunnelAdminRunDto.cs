namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed record FunnelAdminRunDto(Guid Id, DateTimeOffset AsOf, int ParamsVersion, int Evaluated, int Scored, int DurationMs);
