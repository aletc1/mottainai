using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Cards;
using Mottainai.Web.Application.Classification;

namespace Mottainai.Web.Application.Commands.Cards;

public static class CardRules
{
    public const int MaxName = 200;
    public const int MinText = 3;
    public const int MaxText = 100;

    public static bool ValidName(string? name) => name?.Trim() is { Length: > 0 and <= MaxName };

    public static bool ValidText(string? text) => text?.Trim() is { Length: >= MinText and <= MaxText };

    /// <summary>
    /// Whether another card billed to the same account could recognise the same charges: one text holds the other. Every such charge would go to one of the two, and the other card's spending
    /// would leave the totals with nothing in its place.
    /// </summary>
    public static async Task<bool> TextTakenAsync(IAppDbContext db, Guid? settlementAccountId, string text, Guid? exceptCardId, CancellationToken cancellationToken)
    {
        var mine = TextNormalizer.Normalize(text.Trim());
        var others = await db.BankAccounts
            .Where(a => a.SettlementAccountId != null && a.SettlementAccountId == settlementAccountId && a.Id != exceptCardId)
            .Select(a => a.SettlementText)
            .ToListAsync(cancellationToken);

        return others.Select(t => TextNormalizer.Normalize(t?.Trim())).Any(t => t.Length > 0 && (t.Contains(mine, StringComparison.Ordinal) || mine.Contains(t, StringComparison.Ordinal)));
    }

    public static CardChargeDto ToDto(CycleCheck check) => new(check.Date, check.Charged, check.Purchases, check.Status.ToString(), check.From, check.To);
}
