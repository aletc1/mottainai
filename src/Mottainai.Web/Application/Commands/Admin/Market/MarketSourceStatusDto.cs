namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed record MarketSourceStatusDto(string Source, DateTimeOffset? LastSuccessAt, DateTimeOffset? LastFailureAt, string? LastErrorCode, int ConsecutiveFailures);
