using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>
/// A market a stock can be at home on: its region, the OpenFIGI exchange codes of its listings (more than one when a market has segments, such as First North next to the main list) and
/// the suffix Yahoo puts on its symbols (empty for the US).
/// </summary>
public sealed record HomeMarket(string Mic, HomeRegion Region, IReadOnlyList<string> ExchCodes, string Suffix);
