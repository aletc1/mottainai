using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>
/// Adds a stock or ETP the catalogue does not list, by its ISIN: OpenFIGI says what it is, and the asset page then finds its price the way it does for any instrument. Global reference data (ADR 0017):
/// nothing about who asked is stored. An ISIN already known is returned as it is.
/// </summary>
public sealed record LookupInstrument(string? Isin) : IRequest<LookupInstrument, ValueTask<Result<InstrumentSummaryDto>>>;
