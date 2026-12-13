namespace Mottainai.Web.Application.Market;

public sealed record SourceHealthSnapshot(string Source, DateTimeOffset? LastSuccessAt, DateTimeOffset? LastFailureAt, string? LastErrorCode, int ConsecutiveFailures);
