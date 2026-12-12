using System.Text.Json;
using System.Text.Json.Nodes;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Rules;

public sealed class DraftRuleFromTransactionHandler(IAppDbContext db) : IRequestHandler<DraftRuleFromTransaction, ValueTask<Result<RuleDraftDto>>>
{
    private const int MaxName = 60;

    public async ValueTask<Result<RuleDraftDto>> Handle(DraftRuleFromTransaction request, CancellationToken cancellationToken)
    {
        var row = await db.Transactions.AsNoTracking()
            .Where(t => t.Id == request.TransactionId)
            .Select(t => new { t.Id, t.CounterpartyName, t.Description, HasIban = t.CounterpartyIbanHash != null, Amount = t.Amount.Amount })
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return Result.Fail<RuleDraftDto>(ErrorKind.NotFound, "transaction-not-found");
        }

        var counterparty = row.CounterpartyName?.Trim();
        var description = row.Description?.Trim();
        var who = new JsonArray();
        if (!string.IsNullOrEmpty(counterparty))
        {
            who.Add(Condition("counterpartyName", "contains", counterparty));
        }
        else if (!string.IsNullOrEmpty(description))
        {
            who.Add(Condition("description", "contains", description.Length > MaxName ? description[..MaxName] : description));
        }

        if (row.HasIban)
        {
            who.Add(Condition("counterpartyIban", "equals", new JsonObject { ["fromTransaction"] = row.Id.ToString() }));
        }

        var all = new JsonArray();
        if (who.Count == 1)
        {
            all.Add(who[0]!.DeepClone());
        }
        else if (who.Count > 1)
        {
            all.Add(new JsonObject { ["any"] = who });
        }

        all.Add(Condition("sign", "is", row.Amount < 0 ? "debit" : "credit"));

        var title = counterparty ?? description ?? "";
        var name = title.Length > MaxName ? title[..MaxName] : title;

        return Result.Ok(new RuleDraftDto(
            name,
            100,
            JsonDocument.Parse(new JsonObject { ["all"] = all }.ToJsonString()).RootElement.Clone(),
            JsonDocument.Parse("{}").RootElement.Clone()));
    }

    private static JsonObject Condition(string field, string op, JsonNode value) => new() { ["field"] = field, ["op"] = op, ["value"] = value };
}
