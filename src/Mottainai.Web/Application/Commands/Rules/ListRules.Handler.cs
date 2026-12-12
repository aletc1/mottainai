using System.Text.Json;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Rules;

public sealed class ListRulesHandler(IAppDbContext db) : IRequestHandler<ListRules, ValueTask<Result<IReadOnlyList<RuleDto>>>>
{
    public async ValueTask<Result<IReadOnlyList<RuleDto>>> Handle(ListRules request, CancellationToken cancellationToken)
    {
        var rules = await db.ClassificationRules.AsNoTracking().OrderBy(r => r.Priority).ThenBy(r => r.Id).ToListAsync(cancellationToken);

        return Result.Ok<IReadOnlyList<RuleDto>>([.. rules.Select(ToDto)]);
    }

    public static RuleDto ToDto(ClassificationRule r) =>
        new(r.Id, r.Name, r.Priority, r.IsActive, r.IsSystem, r.Version, r.SeedKey, Parse(r.Conditions), Parse(r.Actions), r.UpdatedAt);

    public static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
