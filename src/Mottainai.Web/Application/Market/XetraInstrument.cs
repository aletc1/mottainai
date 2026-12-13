namespace Mottainai.Web.Application.Market;

public sealed record XetraInstrument(string Isin, string Mnemonic, string Name, string? Currency, string? InstrumentType);
