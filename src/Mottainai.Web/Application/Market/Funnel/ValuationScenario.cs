namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>One of the three scenarios of a valuation range: the yearly growth of earnings per share, the price-to-earnings the company is assumed to trade at in the end, the earnings per share then, and the value today of the share at that point.</summary>
public sealed record ValuationScenario(decimal Growth, decimal ExitPe, decimal EpsAtEnd, decimal Value);
