using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>What the nightly job knows about one stock when it decides whether, and in what order, to fetch its fundamentals. Plain values, so the decision is a pure function. <c>HasOfficialAccounts</c> (INV-5): the stock reads an official company's accounts, so Yahoo's are the last thing worth the throttled lane.</summary>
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
    string? SourceIndustry,
    bool HasOfficialAccounts = false);
