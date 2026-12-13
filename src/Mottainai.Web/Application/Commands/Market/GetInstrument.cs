using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>
/// The asset page of an instrument. It loads what is missing or stale (quote, history, profile, description, dividends) in parallel, each bounded, and answers with what is stored if a source fails.
/// <paramref name="Currency"/> (<c>EUR</c>/<c>USD</c>) converts the quote and the dividend amounts.
/// </summary>
public sealed record GetInstrument(string Key, string? Currency) : IRequest<GetInstrument, ValueTask<Result<InstrumentDetailDto>>>;
