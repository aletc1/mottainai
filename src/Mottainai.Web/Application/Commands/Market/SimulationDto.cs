using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>"¿Cuánto tendrías hoy?" with its inputs and currency. Real history, not a projection.</summary>
public sealed record SimulationDto(string Basis, int Years, string? Currency, string? OriginalCurrency, SimulationResult Result);
