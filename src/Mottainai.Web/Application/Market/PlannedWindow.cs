using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>A window that is due. (Kind, Scope, WindowAt) is unique in <c>market_refresh_runs</c>, which is how two replicas plan it once.</summary>
public sealed record PlannedWindow(MarketRunKind Kind, string Scope, DateTimeOffset WindowAt);
