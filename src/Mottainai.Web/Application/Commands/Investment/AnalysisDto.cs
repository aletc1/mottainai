using System.Text.Json;

namespace Mottainai.Web.Application.Commands.Investment;

/// <summary>
/// One saved analysis. <c>Sections</c> is what Claude wrote (plain text, minimal markdown), <c>Context</c> is what the app stamped when it was saved (quote, risk and history dates,
/// asset class: never supplied by the client). <c>OutOfDateReason</c> is <c>age</c> or <c>class-changed</c>.
/// </summary>
public sealed record AnalysisDto(
    int Version,
    int SchemaVersion,
    string Language,
    IReadOnlyDictionary<string, string> Sections,
    JsonElement Context,
    string AssetClass,
    string? SavedBy,
    string? Client,
    string Origin,
    DateTimeOffset CreatedAt,
    bool OutOfDate,
    string? OutOfDateReason);
