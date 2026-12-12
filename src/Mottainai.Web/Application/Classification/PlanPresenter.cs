using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Commands.Rules;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>Turns a plan into the preview the screens show (and the MCP tool will return): counts, totals per currency, the diff and a sample with the names of the categories. Never writes.</summary>
public sealed class PlanPresenter(IAppDbContext db, IClassificationSettings settings)
{
    public async Task<RulePreviewDto> PreviewAsync(ChangePlan plan, ChangeOrigin origin, CancellationToken cancellationToken)
    {
        var sample = plan.Items.Take(ChangeSetSummaries.SampleSize).ToList();
        var ids = sample.Select(i => i.TransactionId).ToList();
        var texts = (await db.Transactions.AsNoTracking().Where(t => ids.Contains(t.Id)).Select(t => new { t.Id, t.Description, t.CounterpartyName }).ToListAsync(cancellationToken)).ToDictionary(t => t.Id);

        string? Name(Guid? category) => category is { } id ? plan.Runtime.Categories.DisplayPath(id) : null;

        return new RulePreviewDto(
            [],
            plan.Scanned,
            plan.Matched,
            plan.LockedMatched,
            [.. plan.MatchedByCurrency.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => new CurrencyTotalDto(c.Key, c.Value.Count, c.Value.Total))],
            plan.Items.Count,
            plan.Items.Count > settings.MaxItems(origin),
            ChangeSetSummaries.Build(plan.Items),
            [.. sample.Select(i => new PreviewItemDto(i.TransactionId, i.BookingDate, i.Amount, i.Currency, texts.GetValueOrDefault(i.TransactionId)?.Description, texts.GetValueOrDefault(i.TransactionId)?.CounterpartyName, i.Before.CategoryId, Name(i.Before.CategoryId), i.After.CategoryId, Name(i.After.CategoryId)))]);
    }
}
