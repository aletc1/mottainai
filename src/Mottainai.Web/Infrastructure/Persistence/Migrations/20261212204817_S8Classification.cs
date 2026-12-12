using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class S8Classification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_categories_tenant_id_parent_id",
                table: "categories");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:ltree", ",,");

            migrationBuilder.AddColumn<Guid>(
                name: "change_set_id",
                table: "transactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "manual_locked",
                table: "transactions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "rule_id",
                table: "transactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                table: "classification_rules",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by_user_id",
                table: "classification_rules",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "name",
                table: "classification_rules",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "seed_key",
                table: "classification_rules",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "classification_rules",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<Guid>(
                name: "updated_by_user_id",
                table: "classification_rules",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "version",
                table: "classification_rules",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AlterColumn<string>(
                name: "key",
                table: "categories",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            // The path of a category is the ids of its ancestors and its own, as hex without dashes (docs/decisions/0011-ltree-hierarchies.md).
            migrationBuilder.AddColumn<string>(
                name: "path",
                table: "categories",
                type: "ltree",
                nullable: true);

            migrationBuilder.Sql("""
                WITH RECURSIVE tree AS (
                    SELECT id, text2ltree(replace(id::text, '-', '')) AS path FROM categories WHERE parent_id IS NULL
                    UNION ALL
                    SELECT c.id, t.path || text2ltree(replace(c.id::text, '-', ''))
                    FROM categories c JOIN tree t ON c.parent_id = t.id
                )
                UPDATE categories SET path = tree.path FROM tree WHERE categories.id = tree.id;

                -- A child with the same nature as its parent now inherits it (null), so changing the parent's reaches the children.
                UPDATE categories c SET nature = NULL FROM categories p WHERE c.parent_id = p.id AND c.nature IS NOT DISTINCT FROM p.nature;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "path",
                table: "categories",
                type: "ltree",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "ltree",
                oldNullable: true);

            // The previous revision (S7) keeps serving while this migration runs and inserts categories without a path (CreateTenant): this trigger
            // fills it, from the parent's. A later migration drops it once no revision before S8 can be running.
            migrationBuilder.Sql("""
                CREATE FUNCTION categories_fill_path() RETURNS trigger LANGUAGE plpgsql AS $fn$
                BEGIN
                  IF NEW.path IS NULL OR nlevel(NEW.path) = 0 THEN
                    NEW.path := COALESCE((SELECT path FROM categories WHERE id = NEW.parent_id), ''::ltree) || text2ltree(replace(NEW.id::text, '-', ''));
                  END IF;
                  RETURN NEW;
                END
                $fn$;
                CREATE TRIGGER categories_fill_path BEFORE INSERT ON categories FOR EACH ROW EXECUTE FUNCTION categories_fill_path();
                """);

            // What a person already decided stays decided, and what had a category but no source is marked as a classification of the system.
            migrationBuilder.Sql("""
                UPDATE transactions SET manual_locked = true WHERE classification_source = 'Manual';
                UPDATE transactions SET classification_source = 'System' WHERE category_id IS NOT NULL AND classification_source IS NULL;
                -- Rows from before the rule language cannot be read by it; they stay, disabled.
                UPDATE classification_rules SET is_active = false WHERE conditions = '{}'::jsonb;
                """);

            migrationBuilder.AddUniqueConstraint(
                name: "ak_classification_rules_tenant_id_id",
                table: "classification_rules",
                columns: new[] { "tenant_id", "id" });

            // xmin (the row version of change_sets) is a system column every table already has: nothing to create.
            migrationBuilder.CreateTable(
                name: "change_sets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    author_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    rule_id = table.Column<Guid>(type: "uuid", nullable: true),
                    rule_version = table.Column<int>(type: "integer", nullable: true),
                    sync_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    summary = table.Column<string>(type: "jsonb", nullable: false),
                    item_count = table.Column<int>(type: "integer", nullable: false),
                    skipped = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    applied_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    applied_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    undone_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    undone_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_change_sets", x => x.id);
                    table.UniqueConstraint("ak_change_sets_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_change_sets_classification_rules_tenant_id_rule_id",
                        columns: x => new { x.tenant_id, x.rule_id },
                        principalTable: "classification_rules",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_change_sets_sync_runs_tenant_id_sync_run_id",
                        columns: x => new { x.tenant_id, x.sync_run_id },
                        principalTable: "sync_runs",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_change_sets_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "classification_rule_versions",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    conditions = table.Column<string>(type: "jsonb", nullable: false),
                    actions = table.Column<string>(type: "jsonb", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_classification_rule_versions", x => new { x.tenant_id, x.rule_id, x.version });
                    table.ForeignKey(
                        name: "fk_classification_rule_versions_classification_rules_tenant_id",
                        columns: x => new { x.tenant_id, x.rule_id },
                        principalTable: "classification_rules",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_classification_rule_versions_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tags",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    path = table.Column<string>(type: "ltree", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tags", x => x.id);
                    table.UniqueConstraint("ak_tags_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_tags_tags_tenant_id_parent_id",
                        columns: x => new { x.tenant_id, x.parent_id },
                        principalTable: "tags",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tags_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "change_set_items",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    change_set_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    before = table.Column<string>(type: "jsonb", nullable: false),
                    after = table.Column<string>(type: "jsonb", nullable: false),
                    outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_change_set_items", x => new { x.tenant_id, x.change_set_id, x.transaction_id });
                    table.ForeignKey(
                        name: "fk_change_set_items_change_sets_tenant_id_change_set_id",
                        columns: x => new { x.tenant_id, x.change_set_id },
                        principalTable: "change_sets",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_change_set_items_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_change_set_items_transactions_tenant_id_transaction_id",
                        columns: x => new { x.tenant_id, x.transaction_id },
                        principalTable: "transactions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "transaction_tags",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transaction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    rule_id = table.Column<Guid>(type: "uuid", nullable: true),
                    change_set_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transaction_tags", x => new { x.tenant_id, x.transaction_id, x.tag_id });
                    table.ForeignKey(
                        name: "fk_transaction_tags_change_sets_tenant_id_change_set_id",
                        columns: x => new { x.tenant_id, x.change_set_id },
                        principalTable: "change_sets",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transaction_tags_classification_rules_tenant_id_rule_id",
                        columns: x => new { x.tenant_id, x.rule_id },
                        principalTable: "classification_rules",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transaction_tags_tags_tenant_id_tag_id",
                        columns: x => new { x.tenant_id, x.tag_id },
                        principalTable: "tags",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transaction_tags_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transaction_tags_transactions_tenant_id_transaction_id",
                        columns: x => new { x.tenant_id, x.transaction_id },
                        principalTable: "transactions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_transactions_tenant_id_change_set_id",
                table: "transactions",
                columns: new[] { "tenant_id", "change_set_id" });

            migrationBuilder.CreateIndex(
                name: "ix_transactions_tenant_id_rule_id",
                table: "transactions",
                columns: new[] { "tenant_id", "rule_id" });

            migrationBuilder.CreateIndex(
                name: "ix_classification_rules_tenant_id_seed_key",
                table: "classification_rules",
                columns: new[] { "tenant_id", "seed_key" },
                unique: true,
                filter: "seed_key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_categories_path",
                table: "categories",
                column: "path")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "ix_categories_tenant_id_parent_id_name",
                table: "categories",
                columns: new[] { "tenant_id", "parent_id", "name" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_change_set_items_tenant_id_transaction_id",
                table: "change_set_items",
                columns: new[] { "tenant_id", "transaction_id" });

            migrationBuilder.CreateIndex(
                name: "ix_change_sets_tenant_id_created_at",
                table: "change_sets",
                columns: new[] { "tenant_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_change_sets_tenant_id_rule_id",
                table: "change_sets",
                columns: new[] { "tenant_id", "rule_id" });

            migrationBuilder.CreateIndex(
                name: "ix_change_sets_tenant_id_sync_run_id",
                table: "change_sets",
                columns: new[] { "tenant_id", "sync_run_id" });

            migrationBuilder.CreateIndex(
                name: "ix_tags_path",
                table: "tags",
                column: "path")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "ix_tags_tenant_id_parent_id_name",
                table: "tags",
                columns: new[] { "tenant_id", "parent_id", "name" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_transaction_tags_tenant_id_change_set_id",
                table: "transaction_tags",
                columns: new[] { "tenant_id", "change_set_id" });

            migrationBuilder.CreateIndex(
                name: "ix_transaction_tags_tenant_id_rule_id",
                table: "transaction_tags",
                columns: new[] { "tenant_id", "rule_id" });

            migrationBuilder.CreateIndex(
                name: "ix_transaction_tags_tenant_id_tag_id",
                table: "transaction_tags",
                columns: new[] { "tenant_id", "tag_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_transactions_change_sets_tenant_id_change_set_id",
                table: "transactions",
                columns: new[] { "tenant_id", "change_set_id" },
                principalTable: "change_sets",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_transactions_classification_rules_tenant_id_rule_id",
                table: "transactions",
                columns: new[] { "tenant_id", "rule_id" },
                principalTable: "classification_rules",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_transactions_change_sets_tenant_id_change_set_id",
                table: "transactions");

            migrationBuilder.DropForeignKey(
                name: "fk_transactions_classification_rules_tenant_id_rule_id",
                table: "transactions");

            migrationBuilder.DropTable(
                name: "change_set_items");

            migrationBuilder.DropTable(
                name: "classification_rule_versions");

            migrationBuilder.DropTable(
                name: "transaction_tags");

            migrationBuilder.DropTable(
                name: "change_sets");

            migrationBuilder.DropTable(
                name: "tags");

            migrationBuilder.DropIndex(
                name: "ix_transactions_tenant_id_change_set_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "ix_transactions_tenant_id_rule_id",
                table: "transactions");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_classification_rules_tenant_id_id",
                table: "classification_rules");

            migrationBuilder.DropIndex(
                name: "ix_classification_rules_tenant_id_seed_key",
                table: "classification_rules");

            migrationBuilder.DropIndex(
                name: "ix_categories_path",
                table: "categories");

            migrationBuilder.DropIndex(
                name: "ix_categories_tenant_id_parent_id_name",
                table: "categories");

            migrationBuilder.DropColumn(
                name: "change_set_id",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "manual_locked",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "rule_id",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "classification_rules");

            migrationBuilder.DropColumn(
                name: "created_by_user_id",
                table: "classification_rules");

            migrationBuilder.DropColumn(
                name: "name",
                table: "classification_rules");

            migrationBuilder.DropColumn(
                name: "seed_key",
                table: "classification_rules");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "classification_rules");

            migrationBuilder.DropColumn(
                name: "updated_by_user_id",
                table: "classification_rules");

            migrationBuilder.DropColumn(
                name: "version",
                table: "classification_rules");

            migrationBuilder.Sql("DROP TRIGGER categories_fill_path ON categories; DROP FUNCTION categories_fill_path();");

            migrationBuilder.DropColumn(
                name: "path",
                table: "categories");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:ltree", ",,");

            migrationBuilder.AlterColumn<string>(
                name: "key",
                table: "categories",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_categories_tenant_id_parent_id",
                table: "categories",
                columns: new[] { "tenant_id", "parent_id" });
        }
    }
}
