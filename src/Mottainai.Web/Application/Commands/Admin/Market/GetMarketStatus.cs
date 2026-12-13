using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed record GetMarketStatus : IRequest<GetMarketStatus, ValueTask<MarketStatusDto>>;
