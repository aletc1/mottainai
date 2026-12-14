using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>A stock's outcome in a run (the latest when none is given): stage, reason, figures, percentiles, valuation range, standing and history.</summary>
public sealed record GetInstrumentFunnel(string Key, Guid? Run) : IRequest<GetInstrumentFunnel, ValueTask<Result<InstrumentFunnelDto>>>;
