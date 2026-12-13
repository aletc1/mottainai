using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>An initial amount and a monthly contribution over the last <paramref name="Years"/> years of an instrument's history.</summary>
public sealed record GetSimulation(string Key, decimal Initial, decimal Monthly, int Years, string? Basis, string? Currency) : IRequest<GetSimulation, ValueTask<Result<SimulationDto>>>;
