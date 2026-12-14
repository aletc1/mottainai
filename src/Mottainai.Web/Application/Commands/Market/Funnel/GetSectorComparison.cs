using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>A stock's figures against the median and quartiles of its sector in a run.</summary>
public sealed record GetSectorComparison(string Key, Guid? Run) : IRequest<GetSectorComparison, ValueTask<Result<SectorComparisonDto>>>;
