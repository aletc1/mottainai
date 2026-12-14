using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>What a list needs of one evaluation: where the company stands (its global rank, or the stage and rule where it stopped) and what places it in a scope. Plain values read from <c>funnel_evaluations</c>.</summary>
public sealed record FocusCompany(Guid InstrumentId, string Key, HomeRegion? Region, string? SectorKey, string? IndustryKey, int? GlobalRank, int Stage, FunnelReason? Reason, string? FailedRule);
