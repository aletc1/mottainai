using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>Pins the Yahoo symbol of an instrument by hand (it then wins over the mapped one). Changing an existing symbol drops the stored prices, which load again from the new one on the next visit.</summary>
public sealed record SetInstrumentSymbol(string Key, string Symbol) : IRequest<SetInstrumentSymbol, ValueTask<Result>>;
