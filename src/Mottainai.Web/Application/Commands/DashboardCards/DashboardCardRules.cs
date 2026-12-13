using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.DashboardCards;

/// <summary>The limits of a card and the checks every command makes before it writes: one definition, so the app and the MCP server refuse the same things.</summary>
public static class DashboardCardRules
{
    public const int MaxCards = 20;
    public const int MaxRows = 12;
    public const int MaxTitleLength = 60;
    public const int MaxLabelLength = 40;

    public static string CleanTitle(string? title) => (title ?? "").Trim();

    /// <summary>A reason in a stable code, or null when the title and the rows are acceptable. The nodes are checked apart, against the family's trees.</summary>
    public static string? Validate(string title, IReadOnlyList<DashboardCardRowInput> rows)
    {
        if (title.Length is 0 or > MaxTitleLength || rows.Count is 0 or > MaxRows)
        {
            return "invalid-card";
        }

        foreach (var row in rows)
        {
            if (row.Label.Trim().Length is 0 or > MaxLabelLength || (row.CategoryId is null && row.TagId is null) || !TryParseSign(row.Sign, out _))
            {
                return "invalid-card";
            }
        }

        return null;
    }

    public static bool TryParseSign(string? value, out CardRowSign sign)
    {
        sign = CardRowSign.Net;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "net":
                return true;
            case "debit":
                sign = CardRowSign.Debit;
                return true;
            case "credit":
                sign = CardRowSign.Credit;
                return true;
            default:
                return false;
        }
    }

    public static string SignName(CardRowSign sign) => sign.ToString().ToLowerInvariant();

    /// <summary>Whether every category and tag the rows name is one of this family's (the tenant filter makes anything else simply absent).</summary>
    public static async Task<bool> NodesExistAsync(IAppDbContext db, IReadOnlyList<DashboardCardRowInput> rows, CancellationToken cancellationToken)
    {
        var categories = rows.Where(r => r.CategoryId is not null).Select(r => r.CategoryId!.Value).Distinct().ToList();
        var tags = rows.Where(r => r.TagId is not null).Select(r => r.TagId!.Value).Distinct().ToList();

        return await db.Categories.CountAsync(c => categories.Contains(c.Id), cancellationToken) == categories.Count
            && await db.Tags.CountAsync(t => tags.Contains(t.Id), cancellationToken) == tags.Count;
    }
}
