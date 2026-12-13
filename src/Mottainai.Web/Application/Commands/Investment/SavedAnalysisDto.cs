namespace Mottainai.Web.Application.Commands.Investment;

/// <summary>What a save answers: the version it created and how many older ones were removed to keep the cap.</summary>
public sealed record SavedAnalysisDto(int Version, int SchemaVersion, DateTimeOffset SavedAt, int Removed);
