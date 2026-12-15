using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>The explorer: instruments by popularity (the curated order, then the name), filtered by text (name, ticker, ISIN), type and "with derivatives". <c>NoAlerts</c> and <c>NoDebtAlerts</c> leave out the stocks whose stored warning checks have an alert (any, or in the debt question); a stock with no stored checks stays.</summary>
public sealed record SearchInstruments(string? Query, string? Type, bool Derivatives, int Page, int PageSize, bool NoAlerts = false, bool NoDebtAlerts = false) : IRequest<SearchInstruments, ValueTask<Result<InstrumentPageDto>>>;
