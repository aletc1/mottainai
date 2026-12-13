using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Investment;

/// <summary>The family's saved analysis of an instrument: the latest, or <paramref name="Version"/>, with the list of versions. Needs a tenant scope.</summary>
public sealed record GetInstrumentAnalysis(string Key, int? Version) : IRequest<GetInstrumentAnalysis, ValueTask<Result<InstrumentAnalysisDto>>>;
