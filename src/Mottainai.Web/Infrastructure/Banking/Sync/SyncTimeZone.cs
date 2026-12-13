using Mottainai.Web.Application.Tenancy;

namespace Mottainai.Web.Infrastructure.Banking.Sync;

/// <summary>The time zone of the sync schedule; the lookup, with its Europe/Madrid fallback, is shared with the families' calendars (<see cref="TenantTimeZone"/>).</summary>
public static class SyncTimeZone
{
    public static TimeZoneInfo Resolve(string id) => TenantTimeZone.Resolve(id);

    public static TimeZoneInfo EuropeMadridByRule() => TenantTimeZone.EuropeMadridByRule();
}
