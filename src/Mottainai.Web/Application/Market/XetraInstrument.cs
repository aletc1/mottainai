namespace Mottainai.Web.Application.Market;

/// <summary>One row of a Deutsche Börse "All tradable instruments" file (Xetra or Frankfurt). <c>PrimaryMic</c> is the instrument's home market where the file says it (Frankfurt lists Tokyo and Hong Kong shares with it).</summary>
public sealed record XetraInstrument(string Isin, string Mnemonic, string Name, string? Currency, string? InstrumentType, string? PrimaryMic = null);
