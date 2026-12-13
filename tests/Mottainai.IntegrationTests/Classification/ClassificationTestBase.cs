using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Commands.Rules;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>A database with one family that has the whole template and the seed rules; helpers write like a person using the screens would.</summary>
public abstract class ClassificationTestBase(PostgresFixture postgres) : IAsyncLifetime
{
    protected const ChangeOrigin Ui = ChangeOrigin.Ui;

    protected TestDatabase Database { get; private set; } = null!;

    protected ClassificationHarness H { get; private set; } = null!;

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    public virtual async ValueTask InitializeAsync()
    {
        Database = await TestDatabase.CreateAsync(postgres);
        H = await ClassificationHarness.CreateAsync(Database);
    }

    public async ValueTask DisposeAsync()
    {
        await H.DisposeAsync();
        await Database.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    protected Task<Guid> CategoryIdAsync(string key) => H.CategoryIdAsync(key);

    protected static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    protected async Task<Guid> NodeAsync(TreeKind kind, string path)
    {
        var created = await H.AskAsync(m => m.Send(new CreateNode(kind, null, null, path, null, null, null, Ui), Ct));
        created.IsSuccess.ShouldBeTrue(created.Code);

        return created.Value!.Id;
    }

    protected async Task<RuleDto> SaveRuleAsync(string name, string conditions, string actions, int priority = 100, bool enabled = true, Guid? id = null)
    {
        var result = await H.AskAsync(m => m.Send(new SaveRule(id, name, priority, enabled, J(conditions), J(actions), Ui), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    protected static string Contains(string text) => $$"""{"all":[{"field":"text","op":"contains","value":"{{text}}"}]}""";

    protected async Task<ChangeSetDto> ProposeAsync(Guid ruleId)
    {
        var result = await H.AskAsync(m => m.Send(new ProposeRuleApply(ruleId, Ui), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    protected async Task<ChangeSetDto> ApplyAsync(Guid changeSetId)
    {
        var result = await H.AskAsync(m => m.Send(new ApplyChangeSet(changeSetId, Ui), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    protected async Task<ChangeSetDto> UndoAsync(Guid changeSetId)
    {
        var result = await H.AskAsync(m => m.Send(new UndoChangeSet(changeSetId, Ui), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    /// <summary>A person's own decision for one movement, applied at once.</summary>
    protected async Task<Web.Application.Common.Result<ChangeSetDto>> ClassifyAsync(Guid transactionId, Guid? category = null, MovementType? type = null, Guid[]? addTags = null, Guid[]? removeTags = null, bool reset = false) =>
        await H.AskAsync(m => m.Send(new ClassifyTransaction(transactionId, new Web.Application.Classification.ManualChange(category, type, addTags ?? [], removeTags ?? [], reset), Ui), Ct));

    /// <summary>Everything a classification run could change, as text, to prove a dry run changed nothing.</summary>
    protected Task<string> FingerprintAsync() =>
        H.QueryAsync(async db =>
        {
            var rows = await db.Transactions.AsNoTracking().OrderBy(t => t.Id).Select(t => new { t.Id, t.CategoryId, t.ClassificationSource, t.RuleId, t.ManualLocked, t.ChangeSetId, t.MovementType, t.UpdatedAt }).ToListAsync(Ct);
            var tags = await db.TransactionTags.AsNoTracking().OrderBy(t => t.TransactionId).ThenBy(t => t.TagId).Select(t => new { t.TransactionId, t.TagId, t.Source }).ToListAsync(Ct);

            return $"{JsonSerializer.Serialize(rows)}|{JsonSerializer.Serialize(tags)}|sets={await db.ChangeSets.CountAsync(Ct)}|items={await db.ChangeSetItems.CountAsync(Ct)}|audit={await db.AuditLog.CountAsync(Ct)}|rules={await db.ClassificationRules.CountAsync(Ct)}|versions={await db.ClassificationRuleVersions.CountAsync(Ct)}";
        });
}
