namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>A company's outcome in one past run.</summary>
public sealed record FunnelStepDto(DateTimeOffset AsOf, int Stage, string? Reason, string? FailedRule, int? GlobalRank);
