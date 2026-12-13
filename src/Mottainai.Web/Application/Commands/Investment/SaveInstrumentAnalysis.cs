using System.Text.Json;
using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Investment;

/// <summary>
/// Saves a new version of the family's analysis of an instrument (ADR 0018: a direct save, not a draft). <paramref name="Sections"/> is validated here against the fixed schema;
/// the app stamps the context itself. <paramref name="Client"/> is the label of the MCP client that wrote it. There is no SPA endpoint for this request.
/// </summary>
public sealed record SaveInstrumentAnalysis(string Key, string Language, JsonElement Sections, string? Client, ChangeOrigin Origin)
    : IRequest<SaveInstrumentAnalysis, ValueTask<Result<SavedAnalysisDto>>>;
