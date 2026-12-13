using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>The explorer: instruments by popularity (the curated order, then the name), filtered by text (name, ticker, ISIN), type and "with derivatives".</summary>
public sealed record SearchInstruments(string? Query, string? Type, bool Derivatives, int Page, int PageSize) : IRequest<SearchInstruments, ValueTask<Result<InstrumentPageDto>>>;
