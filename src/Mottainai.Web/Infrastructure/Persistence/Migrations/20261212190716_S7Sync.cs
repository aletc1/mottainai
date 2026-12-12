using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class S7Sync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "missing_from_source_at",
                table: "transactions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "superseded_by_id",
                table: "transactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "bank_calls",
                table: "sync_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "duration_ms",
                table: "sync_runs",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "scheduled_for",
                table: "sync_runs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tx_cancelled",
                table: "sync_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "tx_missing",
                table: "sync_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "tx_reconciled",
                table: "sync_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "unattended",
                table: "sync_runs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "window_id",
                table: "sync_runs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tx_cancelled",
                table: "sync_run_accounts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "tx_missing",
                table: "sync_run_accounts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "tx_reconciled",
                table: "sync_run_accounts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "consecutive_failures",
                table: "bank_connections",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "next_attempt_at",
                table: "bank_connections",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "sync_windows",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    window_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    duration_ms = table.Column<int>(type: "integer", nullable: true),
                    connections = table.Column<int>(type: "integer", nullable: false),
                    succeeded = table.Column<int>(type: "integer", nullable: false),
                    failed = table.Column<int>(type: "integer", nullable: false),
                    skipped_not_usable = table.Column<int>(type: "integer", nullable: false),
                    skipped_backoff = table.Column<int>(type: "integer", nullable: false),
                    skipped_budget = table.Column<int>(type: "integer", nullable: false),
                    skipped_in_progress = table.Column<int>(type: "integer", nullable: false),
                    tx_new = table.Column<int>(type: "integer", nullable: false),
                    tx_updated = table.Column<int>(type: "integer", nullable: false),
                    tx_reconciled = table.Column<int>(type: "integer", nullable: false),
                    tx_cancelled = table.Column<int>(type: "integer", nullable: false),
                    tx_missing = table.Column<int>(type: "integer", nullable: false),
                    budget_used = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_windows", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_transactions_tenant_id_missing_from_source_at",
                table: "transactions",
                columns: new[] { "tenant_id", "missing_from_source_at" },
                filter: "missing_from_source_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_transactions_tenant_id_superseded_by_id",
                table: "transactions",
                columns: new[] { "tenant_id", "superseded_by_id" });

            migrationBuilder.CreateIndex(
                name: "ix_sync_runs_window_id",
                table: "sync_runs",
                column: "window_id");

            // The unique index below allows one running run per connection: an older duplicate left by S6 (two runs of one connection could overlap) is ended first, keeping the newest.
            migrationBuilder.Sql(
                """
                UPDATE sync_runs SET status = 'Failed', error_code = 'duplicate-run', finished_at = now(), lease_until = NULL
                WHERE status = 'Running'
                  AND EXISTS (SELECT 1 FROM sync_runs newer WHERE newer.bank_connection_id = sync_runs.bank_connection_id AND newer.status = 'Running'
                                AND (newer.started_at, newer.id) > (sync_runs.started_at, sync_runs.id));
                """);

            migrationBuilder.CreateIndex(
                name: "ux_sync_runs_running",
                table: "sync_runs",
                column: "bank_connection_id",
                unique: true,
                filter: "status = 'Running'");

            migrationBuilder.CreateIndex(
                name: "ux_sync_runs_window",
                table: "sync_runs",
                columns: new[] { "bank_connection_id", "scheduled_for" },
                unique: true,
                filter: "scheduled_for IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_sync_windows_window_at",
                table: "sync_windows",
                column: "window_at",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_sync_runs_sync_windows_window_id",
                table: "sync_runs",
                column: "window_id",
                principalTable: "sync_windows",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_transactions_transactions_tenant_id_superseded_by_id",
                table: "transactions",
                columns: new[] { "tenant_id", "superseded_by_id" },
                principalTable: "transactions",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_sync_runs_sync_windows_window_id",
                table: "sync_runs");

            migrationBuilder.DropForeignKey(
                name: "fk_transactions_transactions_tenant_id_superseded_by_id",
                table: "transactions");

            migrationBuilder.DropTable(
                name: "sync_windows");

            migrationBuilder.DropIndex(
                name: "ix_transactions_tenant_id_missing_from_source_at",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "ix_transactions_tenant_id_superseded_by_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "ix_sync_runs_window_id",
                table: "sync_runs");

            migrationBuilder.DropIndex(
                name: "ux_sync_runs_running",
                table: "sync_runs");

            migrationBuilder.DropIndex(
                name: "ux_sync_runs_window",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "missing_from_source_at",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "superseded_by_id",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "bank_calls",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "duration_ms",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "scheduled_for",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "tx_cancelled",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "tx_missing",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "tx_reconciled",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "unattended",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "window_id",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "tx_cancelled",
                table: "sync_run_accounts");

            migrationBuilder.DropColumn(
                name: "tx_missing",
                table: "sync_run_accounts");

            migrationBuilder.DropColumn(
                name: "tx_reconciled",
                table: "sync_run_accounts");

            migrationBuilder.DropColumn(
                name: "consecutive_failures",
                table: "bank_connections");

            migrationBuilder.DropColumn(
                name: "next_attempt_at",
                table: "bank_connections");
        }
    }
}
