using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>What the nightly job knows about one stock when it decides whether, and in what order, to fetch its fundamentals. Plain values, so the decision is a pure function.</summary>
public sealed record FundamentalsCandidate(
    Guid Id,
    string Symbol,
    bool IsActive,
    AssetClass AssetClass,
    HomeRegion? Region,
    string? SecurityType,
    decimal? MarketCapEur,
    DateTimeOffset? FetchedAt,
    DateTimeOffset? LastAttemptAt,
    string? LastErrorCode,
    DateOnly? NextEarningsDate,
    string? SourceIndustry);
