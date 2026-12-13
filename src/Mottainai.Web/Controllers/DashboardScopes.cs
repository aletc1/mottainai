using Mottainai.Web.Application.Dashboard;

namespace Mottainai.Web.Controllers;

/// <summary>Reads the period and the holder every dashboard endpoint takes: a member's id (their share of each account) or <c>joint</c> (the accounts with more than one holder, in full).</summary>
internal static class DashboardScopes
{
    public static bool TryParse(DateOnly? from, DateOnly? to, string? holder, out DashboardScope scope)
    {
        scope = new DashboardScope(from, to, null, false);
        if (string.IsNullOrWhiteSpace(holder))
        {
            return true;
        }

        if (string.Equals(holder, "joint", StringComparison.OrdinalIgnoreCase))
        {
            scope = scope with { JointOnly = true };
            return true;
        }

        if (!Guid.TryParse(holder, out var id))
        {
            return false;
        }

        scope = scope with { HolderUserId = id };
        return true;
    }
}
