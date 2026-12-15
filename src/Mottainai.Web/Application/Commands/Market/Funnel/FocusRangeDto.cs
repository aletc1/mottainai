namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>A company's valuation range as the list draws it: the three values and today's price, all in the accounts' currency (so the bar never mixes two currencies). A range from fixed rules, not a forecast.</summary>
public sealed record FocusRangeDto(decimal Pessimistic, decimal Base, decimal Optimistic, decimal? Price, string Currency);
