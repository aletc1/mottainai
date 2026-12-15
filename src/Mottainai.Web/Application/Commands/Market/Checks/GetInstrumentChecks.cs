using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>The warning checks of a stock. Not found for an instrument that is not a stock.</summary>
public sealed record GetInstrumentChecks(string Key) : IRequest<GetInstrumentChecks, ValueTask<Result<InstrumentChecksDto>>>;
