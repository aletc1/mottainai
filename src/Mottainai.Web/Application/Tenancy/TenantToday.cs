using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Tenancy;

/// <summary>
/// The calendar date in the current family's time zone. A family in Madrid is already in the next month at 00:30 on the 1st while UTC is still on the last day of the old one, and every
/// "this month", "in progress" and "partial" decision follows the date the family sees. Needs a tenant scope.
/// </summary>
public sealed class TenantToday(IAppDbContext db, TimeProvider clock)
{
    public async ValueTask<DateOnly> GetAsync(CancellationToken cancellationToken)
    {
        // The tenant filter leaves exactly the current family's row.
        var id = await db.Tenants.Select(t => t.TimeZone).SingleOrDefaultAsync(cancellationToken) ?? Tenant.DefaultTimeZone;
        return At(clock.GetUtcNow(), id);
    }

    public static DateOnly At(DateTimeOffset instant, string timeZoneId)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, TenantTimeZone.Resolve(timeZoneId)).Date);
}
