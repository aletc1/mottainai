using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>"Run <c>Kind</c> for <c>Scope</c> at this wall-clock time on these days": one rule of the schedule. The instant follows daylight-saving time because it is evaluated on the wall clock.</summary>
public sealed record WindowRule(MarketRunKind Kind, string Scope, TimeZoneInfo Zone, TimeOnly Time, DayOfWeek[] Days);
