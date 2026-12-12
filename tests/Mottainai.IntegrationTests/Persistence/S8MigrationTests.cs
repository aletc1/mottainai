using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Persistence;

/// <summary>The S8 migration against data written by the S7 schema: no classification a person or the import made is lost.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class S8MigrationTests(PostgresFixture postgres)
{
    private const string Empty = "{}";
    private const string S7 = "20261212201920_S7SyncWindowPlanned";

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MigratingFromS7_BuildsThePaths_KeepsEveryClassification_AndMarksTheirSource()
    {
        await using var database = await TestDatabase.CreateAtAsync(postgres, S7);
        var (tenant, account) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var (root, same, other) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        var (manual, unsourced, plain) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());

        // Foreign keys are off for this seeding session only: the point is the shape of the data, not the accounts and connections around it.
        await database.ExecuteAsync($"""
            SET session_replication_role = replica;
            INSERT INTO tenants (id, name, created_at) VALUES ('{tenant}', 'old family', now());
            INSERT INTO categories (id, tenant_id, parent_id, key, name, kind, nature, sort_order, is_active) VALUES
              ('{root}', '{tenant}', NULL, 'housing', 'Vivienda', 'Expense', 'Fixed', 10, true),
              ('{same}', '{tenant}', '{root}', 'housing.rent', 'Alquiler', 'Expense', 'Fixed', 10, true),
              ('{other}', '{tenant}', '{root}', 'housing.maintenance', 'Mantenimiento', 'Expense', 'Essential', 20, true);
            INSERT INTO transactions (id, tenant_id, bank_account_id, source, content_hash, occurrence, status, booking_date, amount, currency, raw, movement_type, category_id, classification_source, created_at, updated_at) VALUES
              ('{manual}', '{tenant}', '{account}', 'EnableBanking', repeat('a', 64), 0, 'Booked', '2026-01-01', -10, 'EUR', '{Empty}', 'Expense', '{same}', 'Manual', now(), now()),
              ('{unsourced}', '{tenant}', '{account}', 'EnableBanking', repeat('b', 64), 0, 'Booked', '2026-01-02', -20, 'EUR', '{Empty}', 'Expense', '{other}', NULL, now(), now()),
              ('{plain}', '{tenant}', '{account}', 'EnableBanking', repeat('c', 64), 0, 'Booked', '2026-01-03', -30, 'EUR', '{Empty}', 'Expense', NULL, NULL, now(), now());
            INSERT INTO classification_rules (id, tenant_id, priority, conditions, actions, is_system, is_active) VALUES ('{Guid.CreateVersion7()}', '{tenant}', 10, '{Empty}', '{Empty}', true, true);
            """);

        await using (var db = database.NewContext())
        {
            await db.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        (await database.ScalarAsync<string>($"SELECT path::text FROM categories WHERE id = '{root}'")).ShouldBe($"{root:N}");
        (await database.ScalarAsync<string>($"SELECT path::text FROM categories WHERE id = '{same}'")).ShouldBe($"{root:N}.{same:N}");
        (await database.ScalarAsync<string>($"SELECT path::text FROM categories WHERE id = '{other}'")).ShouldBe($"{root:N}.{other:N}");

        // A child that had its parent's nature now inherits it; one that differed keeps its own.
        (await database.ScalarAsync<bool>($"SELECT nature IS NULL FROM categories WHERE id = '{same}'")).ShouldBeTrue();
        (await database.ScalarAsync<string>($"SELECT nature FROM categories WHERE id = '{other}'")).ShouldBe("Essential");
        (await database.ScalarAsync<string>($"SELECT nature FROM categories WHERE id = '{root}'")).ShouldBe("Fixed");

        (await database.ScalarAsync<long>("SELECT count(*) FROM transactions")).ShouldBe(3);
        (await database.ScalarAsync<string>($"SELECT category_id::text FROM transactions WHERE id = '{manual}'")).ShouldBe(same.ToString());
        (await database.ScalarAsync<string>($"SELECT classification_source FROM transactions WHERE id = '{manual}'")).ShouldBe("Manual");
        (await database.ScalarAsync<bool>($"SELECT manual_locked FROM transactions WHERE id = '{manual}'")).ShouldBeTrue();

        (await database.ScalarAsync<string>($"SELECT category_id::text FROM transactions WHERE id = '{unsourced}'")).ShouldBe(other.ToString());
        (await database.ScalarAsync<string>($"SELECT classification_source FROM transactions WHERE id = '{unsourced}'")).ShouldBe("System");
        (await database.ScalarAsync<bool>($"SELECT manual_locked FROM transactions WHERE id = '{unsourced}'")).ShouldBeFalse();

        (await database.ScalarAsync<bool>($"SELECT category_id IS NULL AND classification_source IS NULL AND NOT manual_locked FROM transactions WHERE id = '{plain}'")).ShouldBeTrue();

        // A rule of the old shape cannot be read by the rule language: it stays, disabled.
        (await database.ScalarAsync<bool>("SELECT NOT is_active FROM classification_rules")).ShouldBeTrue();
    }
}
