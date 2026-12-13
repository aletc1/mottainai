namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed record MarketRunDto(Guid Id, string Kind, string Scope, DateTimeOffset? WindowAt, string Trigger, string Status, DateTimeOffset CreatedAt, DateTimeOffset? StartedAt, DateTimeOffset? FinishedAt, int Attempt, int Total, int Ok, int Failed, int Skipped, string? ErrorCode);
