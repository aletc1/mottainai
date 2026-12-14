namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>Source health, instruments per class, whether the personal-use sources are on, how many instruments need a person (see <see cref="MarketIssueDto"/>), and the reach of the fundamentals per region and source.</summary>
public sealed record MarketStatusDto(IReadOnlyList<MarketSourceStatusDto> Sources, IReadOnlyDictionary<string, int> ClassCounts, bool PersonalUseSources, int IssueCount, IReadOnlyList<FundamentalsCoverageDto> Coverage);
