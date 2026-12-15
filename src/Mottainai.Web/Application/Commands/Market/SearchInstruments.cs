using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>The explorer: instruments by popularity (the curated order, then the name), filtered by text (name, ticker, ISIN), type and "with derivatives". <c>NoAlerts</c> and <c>NoDebtAlerts</c> leave out the stocks whose stored warning checks have an alert (any, or in the debt question); a stock with no stored checks stays. <c>Region</c> (a home region such as <c>Europe</c>), <c>Sector</c> and <c>Industry</c> (taxonomy keys) and <c>Screen</c> (<c>met</c>) keeps the stocks whose stored initial screen has no criterion not met and none without data (a stock with no stored screen is not "met"). <c>InFocus</c> (the companies in the latest run's global list, the list with its cap per sector) narrow it to stocks; all of them apply before the counts, so the chips still add up.</summary>
public sealed record SearchInstruments(string? Query, string? Type, bool Derivatives, int Page, int PageSize, bool NoAlerts = false, bool NoDebtAlerts = false, string? Region = null, string? Sector = null, string? Industry = null, bool InFocus = false, string? Screen = null) : IRequest<SearchInstruments, ValueTask<Result<InstrumentPageDto>>>;
