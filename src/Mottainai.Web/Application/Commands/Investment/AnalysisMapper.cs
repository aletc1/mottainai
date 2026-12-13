using System.Text.Json;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Application.Investment;

namespace Mottainai.Web.Application.Commands.Investment;

internal static class AnalysisMapper
{
    public static AnalysisDto ToDto(InstrumentAnalysis row, AssetClass currentClass, string zone, DateTimeOffset now, string? savedBy)
    {
        // The document rents pooled buffers until it is disposed; the clone outlives it.
        using var context = JsonDocument.Parse(row.Context);
        var reason = AnalysisFreshness.OutOfDateReason(row.CreatedAt, row.AssetClass, currentClass, zone, now);
        return new AnalysisDto(
            row.Version,
            row.SchemaVersion,
            row.Language,
            JsonSerializer.Deserialize<Dictionary<string, string>>(row.Sections) ?? [],
            context.RootElement.Clone(),
            row.AssetClass.ToString().ToLowerInvariant(),
            savedBy,
            row.McpClient,
            row.Origin.ToString(),
            row.CreatedAt,
            reason is not null,
            reason);
    }
}
