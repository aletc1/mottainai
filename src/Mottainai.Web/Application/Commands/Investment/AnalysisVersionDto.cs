namespace Mottainai.Web.Application.Commands.Investment;

public sealed record AnalysisVersionDto(int Version, DateTimeOffset CreatedAt, string? SavedBy, string? Client, bool OutOfDate);
