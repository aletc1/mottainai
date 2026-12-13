using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Investment;

/// <summary>
/// When a saved analysis stops being current: more than 90 days old by the family's calendar (not UTC's), or the asset class changed since it was written (the analysis
/// described something else). One rule for the page, the explorer mark and the MCP tools.
/// </summary>
public static class AnalysisFreshness
{
    public const int MaxAgeDays = 90;

    /// <summary><c>class-changed</c>, <c>age</c>, or null when it is current.</summary>
    public static string? OutOfDateReason(DateTimeOffset savedAt, AssetClass savedClass, AssetClass currentClass, string timeZoneId, DateTimeOffset now)
    {
        if (savedClass != currentClass)
        {
            return "class-changed";
        }

        return TenantToday.At(now, timeZoneId).DayNumber - TenantToday.At(savedAt, timeZoneId).DayNumber > MaxAgeDays ? "age" : null;
    }

    /// <summary>The current family's time zone. Needs a tenant scope: the filter leaves exactly its row.</summary>
    public static async Task<string> ZoneAsync(IAppDbContext db, CancellationToken cancellationToken) =>
        await db.Tenants.Select(t => t.TimeZone).SingleOrDefaultAsync(cancellationToken) ?? Tenant.DefaultTimeZone;
}
