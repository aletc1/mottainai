namespace Mottainai.Web.Application.Market;

/// <summary>
/// "¿Cuánto tendrías hoy?": what a regular contribution and a lump sum of the same total would be worth now. <c>Truncated</c> is true when the asset has less history than asked
/// for, so the simulation starts later (the figures describe what was actually simulated).
/// </summary>
public sealed record SimulationResult(DateOnly StartMonth, int Months, decimal Contributed, decimal TodayMonthly, decimal TodayLumpSum, bool Truncated, IReadOnlyList<SimulationPoint> Points);
