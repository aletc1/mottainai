namespace Mottainai.Web.Application.Market;

public sealed record SimulationPoint(DateOnly Date, decimal Contributed, decimal Monthly, decimal LumpSum);
