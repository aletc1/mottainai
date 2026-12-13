using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed record ListMarketIssues : IRequest<ListMarketIssues, ValueTask<IReadOnlyList<MarketIssueDto>>>
{
    public const int PerReason = 100;
}
