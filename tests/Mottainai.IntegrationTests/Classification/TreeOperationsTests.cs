using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Tenants;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>Category and tag tree operations on the real database: paths in ltree, cycles, protected nodes, archive, isolation.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class TreeOperationsTests(PostgresFixture postgres) : TwoFamiliesTestBase(postgres)
{
    private const ChangeOrigin Ui = ChangeOrigin.Ui;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A family with the whole template, so the tests run on the real tree.</summary>
    private async Task<(Guid TenantId, Guid UserId)> TemplateFamilyAsync()
    {
        await using var db = Database.NewContext();
        var tenantId = await new CreateTenantHandler(db, Database.Tenancy, TimeProvider.System).Handle(new CreateTenant("Template"), Ct);

        return (tenantId, Guid.CreateVersion7());
    }

    private async Task<Result<CreatedNodeDto>> CreateAsync(Guid tenantId, TreeKind kind, string? name = null, string? path = null, Guid? parentId = null, CategoryNature? nature = null, CategoryKind? categoryKind = null)
    {
        using var scope = Database.AsTenant(tenantId);
        await using var db = Database.NewContext();

        return await new CreateNodeHandler(db, new TestCurrentUser(null, tenantId), TimeProvider.System).Handle(new CreateNode(kind, parentId, name, path, categoryKind, nature, null, Ui), Ct);
    }

    private async Task<Result> MoveAsync(Guid tenantId, TreeKind kind, Guid id, Guid? newParent)
    {
        using var scope = Database.AsTenant(tenantId);
        await using var db = Database.NewContext();

        return await new MoveNodeHandler(db, new TestCurrentUser(null, tenantId), TimeProvider.System).Handle(new MoveNode(kind, id, newParent, Ui), Ct);
    }

    private async Task<Result> ArchiveAsync(Guid tenantId, TreeKind kind, Guid id, bool archive)
    {
        using var scope = Database.AsTenant(tenantId);
        await using var db = Database.NewContext();

        return await new ArchiveNodeHandler(db, new TestCurrentUser(null, tenantId), TimeProvider.System).Handle(new ArchiveNode(kind, id, archive, Ui), Ct);
    }

    private async Task<Result> RenameAsync(Guid tenantId, TreeKind kind, Guid id, string name)
    {
        using var scope = Database.AsTenant(tenantId);
        await using var db = Database.NewContext();

        return await new RenameNodeHandler(db, new TestCurrentUser(null, tenantId), TimeProvider.System).Handle(new RenameNode(kind, id, name, Ui), Ct);
    }

    private async Task<IReadOnlyList<TreeNodeDto>> TreeAsync(Guid tenantId, TreeKind kind, bool archived = false)
    {
        using var scope = Database.AsTenant(tenantId);
        await using var db = Database.NewContext();

        return (await new GetTreeHandler(db).Handle(new GetTree(kind, archived), Ct)).Value!;
    }

    private async Task<Guid> KeyedAsync(Guid tenantId, string key)
    {
        using var scope = Database.AsTenant(tenantId);
        await using var db = Database.NewContext();

        return (await db.Categories.SingleAsync(c => c.Key == key, Ct)).Id;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task CreatingByPath_CreatesTheMissingAncestors_AndRepeatingItChangesNothing()
    {
        var (tenant, _) = await TemplateFamilyAsync();

        var first = await CreateAsync(tenant, TreeKind.Category, path: "Housekeeping/Taxes");
        var again = await CreateAsync(tenant, TreeKind.Category, path: "housekeeping/TAXES");

        first.IsSuccess.ShouldBeTrue();
        first.Value!.Created.ShouldBeTrue();
        first.Value.CreatedIds.Count.ShouldBe(2);
        first.Value.Path.ShouldBe("Housekeeping/Taxes");
        again.Value!.Created.ShouldBeFalse();
        again.Value.Id.ShouldBe(first.Value.Id);
        again.Value.CreatedIds.ShouldBeEmpty();

        var tree = await TreeAsync(tenant, TreeKind.Category);
        tree.Count(n => n.Name == "Housekeeping").ShouldBe(1);
        var taxes = tree.Single(n => n.Path == "Housekeeping/Taxes");
        taxes.Depth.ShouldBe(2);
        taxes.Kind.ShouldBe("Expense");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryPathInTheDatabase_IsItsParentsPathPlusItsOwnId()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        await CreateAsync(tenant, TreeKind.Category, path: "Housekeeping/Salary");

        var wrong = await Database.ScalarAsync<long>($"""
            SELECT count(*) FROM categories c LEFT JOIN categories p ON p.id = c.parent_id
            WHERE c.tenant_id = '{tenant}'
              AND c.path::text <> COALESCE(p.path::text || '.', '') || replace(c.id::text, '-', '')
            """);

        wrong.ShouldBe(0);
        (await Database.ScalarAsync<long>($"SELECT count(*) FROM categories c JOIN categories p ON p.id = c.parent_id WHERE c.tenant_id = '{tenant}' AND NOT (c.path <@ p.path)")).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ANewChild_HasTheKindOfItsTree_AndANewRootTheKindAskedFor()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        var income = await KeyedAsync(tenant, "income");

        var child = await CreateAsync(tenant, TreeKind.Category, name: "Freelance", parentId: income);
        var root = await CreateAsync(tenant, TreeKind.Category, name: "Gifts received", categoryKind: CategoryKind.Income);

        (await TreeAsync(tenant, TreeKind.Category)).Single(n => n.Id == child.Value!.Id).Kind.ShouldBe("Income");
        (await TreeAsync(tenant, TreeKind.Category)).Single(n => n.Id == root.Value!.Id).Kind.ShouldBe("Income");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("A/B", "x")]
    [InlineData("Name", "Path")]
    [Trait("Category", "Integration")]
    public async Task CreatingWithNeitherOrBothOfNameAndPath_OrASeparatorInTheName_IsInvalid(string? name, string? path)
    {
        var (tenant, _) = await TemplateFamilyAsync();

        var result = await CreateAsync(tenant, TreeKind.Category, name: name, path: path);

        result.Kind.ShouldBe(ErrorKind.Invalid);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Renaming_ToASiblingsName_IsAConflict_IgnoringCase_AndOtherwiseKeepsThePath()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        var salary = (await CreateAsync(tenant, TreeKind.Category, path: "Housekeeping/Salary")).Value!;
        var taxes = (await CreateAsync(tenant, TreeKind.Category, path: "Housekeeping/Taxes")).Value!;
        var before = await Database.ScalarAsync<string>($"SELECT path::text FROM categories WHERE id = '{salary.Id}'");

        (await RenameAsync(tenant, TreeKind.Category, salary.Id, "taxes")).Code.ShouldBe("duplicate-name");
        (await RenameAsync(tenant, TreeKind.Category, salary.Id, "Wages")).IsSuccess.ShouldBeTrue();

        (await Database.ScalarAsync<string>($"SELECT path::text FROM categories WHERE id = '{salary.Id}'")).ShouldBe(before);
        (await TreeAsync(tenant, TreeKind.Category)).Select(n => n.Path).ShouldContain("Housekeeping/Wages");
        taxes.Created.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Moving_RewritesThePathsOfTheWholeSubtree_InOneStep()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        var social = (await CreateAsync(tenant, TreeKind.Category, path: "Housekeeping/Taxes/Social security")).Value!;
        var taxes = (await CreateAsync(tenant, TreeKind.Category, path: "Housekeeping/Taxes")).Value!;
        var other = (await CreateAsync(tenant, TreeKind.Category, path: "Family")).Value!;

        (await MoveAsync(tenant, TreeKind.Category, taxes.Id, other.Id)).IsSuccess.ShouldBeTrue();

        var tree = await TreeAsync(tenant, TreeKind.Category);
        tree.Single(n => n.Id == social.Id).Path.ShouldBe("Family/Taxes/Social security");
        (await Database.ScalarAsync<long>($"SELECT count(*) FROM categories c JOIN categories p ON p.id = c.parent_id WHERE c.tenant_id = '{tenant}' AND NOT (c.path <@ p.path)")).ShouldBe(0);
        (await Database.ScalarAsync<long>($"SELECT count(*) FROM categories a JOIN categories b ON a.id <> b.id AND a.path = b.path WHERE a.tenant_id = '{tenant}'")).ShouldBe(0);
        (await Database.ScalarAsync<bool>($"SELECT (SELECT path FROM categories WHERE id = '{social.Id}') <@ (SELECT path FROM categories WHERE id = '{other.Id}')")).ShouldBeTrue();
        (await Database.ScalarAsync<bool>($"SELECT NOT ((SELECT path FROM categories WHERE id = '{social.Id}') <@ (SELECT path FROM categories WHERE name = 'Housekeeping' AND tenant_id = '{tenant}'))")).ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Moving_IntoItselfOrItsOwnDescendant_IsACycle_AndChangesNothing()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        var social = (await CreateAsync(tenant, TreeKind.Category, path: "Top/Mid/Social")).Value!;
        var top = (await CreateAsync(tenant, TreeKind.Category, path: "Top")).Value!;
        var snapshot = await Database.ScalarAsync<string>($"SELECT string_agg(path::text, ',' ORDER BY id) FROM categories WHERE tenant_id = '{tenant}'");

        (await MoveAsync(tenant, TreeKind.Category, top.Id, social.Id)).Code.ShouldBe("cycle");
        (await MoveAsync(tenant, TreeKind.Category, top.Id, top.Id)).Code.ShouldBe("cycle");

        (await Database.ScalarAsync<string>($"SELECT string_agg(path::text, ',' ORDER BY id) FROM categories WHERE tenant_id = '{tenant}'")).ShouldBe(snapshot);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Moving_ToAnotherTree_MakesTheWholeSubtreeTakeItsKind_AndToTheTopLevelKeepsIt()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        var leaf = (await CreateAsync(tenant, TreeKind.Category, path: "Extras/Deep")).Value!;
        var extras = (await CreateAsync(tenant, TreeKind.Category, path: "Extras")).Value!;
        var income = await KeyedAsync(tenant, "income");

        (await MoveAsync(tenant, TreeKind.Category, extras.Id, income)).IsSuccess.ShouldBeTrue();
        (await TreeAsync(tenant, TreeKind.Category)).Single(n => n.Id == leaf.Id).Kind.ShouldBe("Income");

        (await MoveAsync(tenant, TreeKind.Category, extras.Id, null)).IsSuccess.ShouldBeTrue();
        var tree = await TreeAsync(tenant, TreeKind.Category);
        tree.Single(n => n.Id == extras.Id).Depth.ShouldBe(1);
        tree.Single(n => n.Id == extras.Id).Kind.ShouldBe("Income");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Moving_ToWhereASiblingHasThatName_IsAConflict()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        var a = (await CreateAsync(tenant, TreeKind.Category, path: "A/Same")).Value!;
        var b = (await CreateAsync(tenant, TreeKind.Category, path: "B/Same")).Value!;
        var bRoot = (await CreateAsync(tenant, TreeKind.Category, path: "B")).Value!;

        (await MoveAsync(tenant, TreeKind.Category, a.Id, bRoot.Id)).Code.ShouldBe("duplicate-name");
        b.Created.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSystemNodes_CanBeRenamed_AndGetChildren_ButNeverMovedOrArchived()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        var transfers = await KeyedAsync(tenant, "internal_transfer");
        var leisure = await KeyedAsync(tenant, "leisure");

        (await MoveAsync(tenant, TreeKind.Category, transfers, leisure)).Code.ShouldBe("node-protected");
        (await ArchiveAsync(tenant, TreeKind.Category, transfers, archive: true)).Code.ShouldBe("node-protected");
        (await RenameAsync(tenant, TreeKind.Category, transfers, "Movimientos propios")).IsSuccess.ShouldBeTrue();
        (await CreateAsync(tenant, TreeKind.Category, name: "Between my banks", parentId: transfers)).IsSuccess.ShouldBeTrue();

        var node = (await TreeAsync(tenant, TreeKind.Category)).Single(n => n.Id == transfers);
        node.IsProtected.ShouldBeTrue();
        node.Name.ShouldBe("Movimientos propios");

        // Archiving a parent of a system node is refused too: it would archive the system node with it.
        var savings = await KeyedAsync(tenant, "savings_investments");
        (await ArchiveAsync(tenant, TreeKind.Category, savings, archive: true)).Code.ShouldBe("node-protected");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Archiving_HidesTheSubtree_Unarchiving_RestoresOnlyTheNode_AndNeedsAnActiveParent()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        var social = (await CreateAsync(tenant, TreeKind.Category, path: "Housekeeping/Taxes/Social")).Value!;
        var taxes = (await CreateAsync(tenant, TreeKind.Category, path: "Housekeeping/Taxes")).Value!;
        var housekeeping = (await CreateAsync(tenant, TreeKind.Category, path: "Housekeeping")).Value!;

        (await ArchiveAsync(tenant, TreeKind.Category, housekeeping.Id, archive: true)).IsSuccess.ShouldBeTrue();

        (await TreeAsync(tenant, TreeKind.Category)).Select(n => n.Id).ShouldNotContain(social.Id);
        (await TreeAsync(tenant, TreeKind.Category, archived: true)).Single(n => n.Id == social.Id).IsActive.ShouldBeFalse();
        (await ArchiveAsync(tenant, TreeKind.Category, taxes.Id, archive: false)).Code.ShouldBe("parent-archived");
        (await CreateAsync(tenant, TreeKind.Category, path: "Housekeeping/Taxes/New")).Code.ShouldBe("node-archived");

        (await ArchiveAsync(tenant, TreeKind.Category, housekeeping.Id, archive: false)).IsSuccess.ShouldBeTrue();
        // Only the node comes back: the children stay archived until each is restored, so one archived on its own earlier is never reactivated by surprise.
        var after = await TreeAsync(tenant, TreeKind.Category, archived: true);
        after.Single(n => n.Id == housekeeping.Id).IsActive.ShouldBeTrue();
        after.Single(n => n.Id == taxes.Id).IsActive.ShouldBeFalse();
        (await ArchiveAsync(tenant, TreeKind.Category, taxes.Id, archive: false)).IsSuccess.ShouldBeTrue();
        (await ArchiveAsync(tenant, TreeKind.Category, social.Id, archive: false)).IsSuccess.ShouldBeTrue();
        (await TreeAsync(tenant, TreeKind.Category)).Single(n => n.Id == social.Id).IsActive.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheTreesDepthIsLimited()
    {
        var (tenant, _) = await TemplateFamilyAsync();

        (await CreateAsync(tenant, TreeKind.Category, path: "1/2/3/4/5/6/7/8")).IsSuccess.ShouldBeTrue();
        (await CreateAsync(tenant, TreeKind.Category, path: "1/2/3/4/5/6/7/8/9")).Code.ShouldBe("max-depth");

        var nine = (await CreateAsync(tenant, TreeKind.Category, path: "Short")).Value!;
        (await MoveAsync(tenant, TreeKind.Category, nine.Id, (await CreateAsync(tenant, TreeKind.Category, path: "1/2/3/4/5/6/7/8")).Value!.Id)).Code.ShouldBe("max-depth");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Nature_IsInherited_UntilANodeSetsItsOwn_AndCanBeInheritedAgain()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        var housing = await KeyedAsync(tenant, "housing");
        var child = (await CreateAsync(tenant, TreeKind.Category, name: "Garage", parentId: housing)).Value!;

        (await TreeAsync(tenant, TreeKind.Category)).Single(n => n.Id == child.Id).EffectiveNature.ShouldBe("Fixed");

        using (Database.AsTenant(tenant))
        {
            await using var db = Database.NewContext();
            var handler = new SetNodeStyleHandler(db, new TestCurrentUser(null, tenant), TimeProvider.System);
            (await handler.Handle(new SetNodeStyle(TreeKind.Category, child.Id, "#112233", CategoryNature.Discretionary, false, Ui), Ct)).IsSuccess.ShouldBeTrue();
        }

        var set = (await TreeAsync(tenant, TreeKind.Category)).Single(n => n.Id == child.Id);
        (set.Nature, set.EffectiveNature, set.Color).ShouldBe(("Discretionary", "Discretionary", "#112233"));

        using (Database.AsTenant(tenant))
        {
            await using var db = Database.NewContext();
            var handler = new SetNodeStyleHandler(db, new TestCurrentUser(null, tenant), TimeProvider.System);
            (await handler.Handle(new SetNodeStyle(TreeKind.Category, child.Id, null, null, true, Ui), Ct)).IsSuccess.ShouldBeTrue();
        }

        var inherited = (await TreeAsync(tenant, TreeKind.Category)).Single(n => n.Id == child.Id);
        (inherited.Nature, inherited.EffectiveNature, inherited.Color).ShouldBe((null, "Fixed", null));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Tags_FormTheirOwnTree_WithTheSameOperations()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        var social = (await CreateAsync(tenant, TreeKind.Tag, path: "Taxes/Social security")).Value!;
        var taxes = (await CreateAsync(tenant, TreeKind.Tag, path: "Taxes")).Value!;
        var top = (await CreateAsync(tenant, TreeKind.Tag, path: "Housekeeping")).Value!;

        (await MoveAsync(tenant, TreeKind.Tag, taxes.Id, top.Id)).IsSuccess.ShouldBeTrue();
        (await MoveAsync(tenant, TreeKind.Tag, top.Id, social.Id)).Code.ShouldBe("cycle");
        (await ArchiveAsync(tenant, TreeKind.Tag, taxes.Id, archive: true)).IsSuccess.ShouldBeTrue();

        var tags = await TreeAsync(tenant, TreeKind.Tag, archived: true);
        tags.Single(n => n.Id == social.Id).Path.ShouldBe("Housekeeping/Taxes/Social security");
        tags.Single(n => n.Id == social.Id).IsActive.ShouldBeFalse();
        tags.ShouldAllBe(n => n.Kind == null && n.Nature == null);
        (await TreeAsync(tenant, TreeKind.Category)).Select(n => n.Name).ShouldNotContain("Housekeeping");
        (await Database.ScalarAsync<long>($"SELECT count(*) FROM tags t JOIN tags p ON p.id = t.parent_id WHERE t.tenant_id = '{tenant}' AND NOT (t.path <@ p.path)")).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ATagCannotHaveANature_OrACategoryKind()
    {
        var (tenant, _) = await TemplateFamilyAsync();

        (await CreateAsync(tenant, TreeKind.Tag, name: "x", nature: CategoryNature.Fixed)).Kind.ShouldBe(ErrorKind.Invalid);
        (await CreateAsync(tenant, TreeKind.Tag, name: "x", categoryKind: CategoryKind.Income)).Kind.ShouldBe(ErrorKind.Invalid);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamilysNodes_CannotBeSeen_RenamedMovedOrArchived()
    {
        var (other, _) = await TemplateFamilyAsync();
        var foreign = (await CreateAsync(other, TreeKind.Category, path: "Private")).Value!;
        var foreignTag = (await CreateAsync(other, TreeKind.Tag, path: "Private tag")).Value!;
        var before = await Database.ScalarAsync<string>($"SELECT string_agg(name || path::text || is_active::text, ',' ORDER BY id) FROM categories WHERE tenant_id = '{other}'");

        // Family A, which has its own two categories, acts on the other family's ids.
        (await RenameAsync(A.TenantId, TreeKind.Category, foreign.Id, "Mine now")).Code.ShouldBe("node-not-found");
        (await MoveAsync(A.TenantId, TreeKind.Category, foreign.Id, null)).Code.ShouldBe("node-not-found");
        (await ArchiveAsync(A.TenantId, TreeKind.Category, foreign.Id, archive: true)).Code.ShouldBe("node-not-found");
        (await ArchiveAsync(A.TenantId, TreeKind.Tag, foreignTag.Id, archive: true)).Code.ShouldBe("node-not-found");
        (await MoveAsync(A.TenantId, TreeKind.Category, A.CategoryId, foreign.Id)).Code.ShouldBe("parent-not-found");
        (await CreateAsync(A.TenantId, TreeKind.Category, name: "x", parentId: foreign.Id)).Code.ShouldBe("parent-not-found");

        (await TreeAsync(A.TenantId, TreeKind.Category, archived: true)).Select(n => n.Id).ShouldNotContain(foreign.Id);
        (await TreeAsync(A.TenantId, TreeKind.Tag, archived: true)).Select(n => n.Id).ShouldNotContain(foreignTag.Id);
        (await Database.ScalarAsync<string>($"SELECT string_agg(name || path::text || is_active::text, ',' ORDER BY id) FROM categories WHERE tenant_id = '{other}'")).ShouldBe(before);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryTreeChange_IsAudited_WithIdsAndTheOrigin_AndNoNames()
    {
        var (tenant, _) = await TemplateFamilyAsync();
        var node = (await CreateAsync(tenant, TreeKind.Category, path: "Confidential name/Child")).Value!;
        await RenameAsync(tenant, TreeKind.Category, node.Id, "Another confidential name");

        var rows = await Database.ScalarAsync<string>($"SELECT string_agg(action || ' ' || details::text, ' | ' ORDER BY at) FROM audit_log WHERE tenant_id = '{tenant}'");

        rows.ShouldContain("tree.node.created");
        rows.ShouldContain("tree.node.renamed");
        rows.ShouldContain("\"origin\": \"Ui\"");
        rows.ShouldNotContain("confidential", Case.Insensitive);
    }
}
