namespace Mottainai.Web.Application.Commands.Investment;

/// <summary><c>Analysis</c> is the version asked for (the latest by default), null when the family has none; <c>Versions</c> lists every live version, newest first.</summary>
public sealed record InstrumentAnalysisDto(string Key, AnalysisDto? Analysis, IReadOnlyList<AnalysisVersionDto> Versions);
