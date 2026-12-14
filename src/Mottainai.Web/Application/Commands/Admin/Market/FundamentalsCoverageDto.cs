namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>
/// How far the fundamentals reach in one home region (<c>Region</c> is empty for stocks whose home market is not known yet): active stocks, how many have a home symbol, a known market cap, belong to the
/// universe (cap at or above the threshold), have no sector, and per source how many have at least four fiscal years stored.
/// </summary>
public sealed record FundamentalsCoverageDto(string Region, int Stocks, int WithSymbol, int WithCap, int InUniverse, int WithoutSector, IReadOnlyDictionary<string, int> WithFourYears);
