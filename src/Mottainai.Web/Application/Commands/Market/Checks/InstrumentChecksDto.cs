namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>
/// The warning checks of a stock: the lines (computed by code from stored data, the same for everybody), the counts, "Before you place an order" (live), when they were computed, the version of the thresholds and the weekly run
/// and risk-free reference they used. General information, not advice.
/// </summary>
public sealed record InstrumentChecksDto(
    string Key,
    string Name,
    IReadOnlyList<CheckLineDto> Checks,
    CheckSummaryDto Summary,
    IReadOnlyList<OrderLineDto> BeforeOrder,
    string? Market,
    DateTimeOffset? ComputedAt,
    int? ParamsVersion,
    Guid? FunnelRun,
    DateTimeOffset? FunnelAsOf,
    CheckReferenceDto? Reference,
    ScreenDto? Screen = null);
