using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>The price series of a range (<c>1D</c>, <c>1M</c>, <c>6M</c>, <c>1Y</c>, <c>5Y</c>, <c>MAX</c>) on a basis (<c>TotalReturn</c> uses the adjusted close, <c>PriceOnly</c> the close). 1D is intraday.</summary>
public sealed record GetInstrumentHistory(string Key, string Range, string? Basis, string? Currency) : IRequest<GetInstrumentHistory, ValueTask<Result<InstrumentHistoryDto>>>;
