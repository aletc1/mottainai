using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class S6ConnectorsAndImport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // xmin (the row version of sync_runs and bank_authorisations) is a system column every table already has: nothing to create.
            migrationBuilder.DropIndex(
                name: "ix_eb_applications_tenant_id_eb_app_id",
                table: "eb_applications");

            migrationBuilder.AddColumn<int>(
                name: "attempt",
                table: "sync_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "lease_until",
                table: "sync_runs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "requested_by_user_id",
                table: "sync_runs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tx_skipped",
                table: "sync_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<string>(
                name: "eb_app_id",
                table: "eb_applications",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at",
                table: "eb_applications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "public_certificate_pem",
                table: "eb_applications",
                type: "character varying(8000)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "validated_at",
                table: "eb_applications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                table: "bank_connections",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "psu_type",
                table: "bank_connections",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "bank_accounts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Current");

            migrationBuilder.AddUniqueConstraint(
                name: "ak_sync_runs_tenant_id_id",
                table: "sync_runs",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.CreateTable(
                name: "bank_authorisations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    eb_application_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bank_connection_id = table.Column<Guid>(type: "uuid", nullable: true),
                    aspsp_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    aspsp_country = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false),
                    psu_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    valid_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    state_hash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    outcome_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bank_authorisations", x => x.id);
                    table.ForeignKey(
                        name: "fk_bank_authorisations_bank_connections_tenant_id_bank_connect",
                        columns: x => new { x.tenant_id, x.bank_connection_id },
                        principalTable: "bank_connections",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bank_authorisations_eb_applications_tenant_id_eb_applicatio",
                        columns: x => new { x.tenant_id, x.eb_application_id },
                        principalTable: "eb_applications",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bank_authorisations_tenant_members_tenant_id_user_id",
                        columns: x => new { x.tenant_id, x.user_id },
                        principalTable: "tenant_members",
                        principalColumns: new[] { "tenant_id", "user_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bank_authorisations_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "bank_connection_accounts",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bank_connection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bank_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    eb_account_uid = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bank_connection_accounts", x => new { x.tenant_id, x.bank_connection_id, x.bank_account_id });
                    table.ForeignKey(
                        name: "fk_bank_connection_accounts_bank_accounts_tenant_id_bank_accou",
                        columns: x => new { x.tenant_id, x.bank_account_id },
                        principalTable: "bank_accounts",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bank_connection_accounts_bank_connections_tenant_id_bank_co",
                        columns: x => new { x.tenant_id, x.bank_connection_id },
                        principalTable: "bank_connections",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bank_connection_accounts_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sync_run_accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sync_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bank_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tx_new = table.Column<int>(type: "integer", nullable: false),
                    tx_updated = table.Column<int>(type: "integer", nullable: false),
                    tx_skipped = table.Column<int>(type: "integer", nullable: false),
                    oldest_booking_date = table.Column<DateOnly>(type: "date", nullable: true),
                    newest_booking_date = table.Column<DateOnly>(type: "date", nullable: true),
                    strategy = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_run_accounts", x => x.id);
                    table.ForeignKey(
                        name: "fk_sync_run_accounts_bank_accounts_tenant_id_bank_account_id",
                        columns: x => new { x.tenant_id, x.bank_account_id },
                        principalTable: "bank_accounts",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sync_run_accounts_sync_runs_tenant_id_sync_run_id",
                        columns: x => new { x.tenant_id, x.sync_run_id },
                        principalTable: "sync_runs",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sync_run_accounts_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sync_runs_status_lease_until",
                table: "sync_runs",
                columns: new[] { "status", "lease_until" });

            migrationBuilder.CreateIndex(
                name: "ix_eb_applications_tenant_id_eb_app_id",
                table: "eb_applications",
                columns: new[] { "tenant_id", "eb_app_id" },
                unique: true,
                filter: "eb_app_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_bank_authorisations_state_hash",
                table: "bank_authorisations",
                column: "state_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_bank_authorisations_tenant_id_bank_connection_id",
                table: "bank_authorisations",
                columns: new[] { "tenant_id", "bank_connection_id" });

            migrationBuilder.CreateIndex(
                name: "ix_bank_authorisations_tenant_id_created_at",
                table: "bank_authorisations",
                columns: new[] { "tenant_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_bank_authorisations_tenant_id_eb_application_id",
                table: "bank_authorisations",
                columns: new[] { "tenant_id", "eb_application_id" });

            migrationBuilder.CreateIndex(
                name: "ix_bank_authorisations_tenant_id_user_id",
                table: "bank_authorisations",
                columns: new[] { "tenant_id", "user_id" });

            migrationBuilder.CreateIndex(
                name: "ix_bank_connection_accounts_tenant_id_bank_account_id",
                table: "bank_connection_accounts",
                columns: new[] { "tenant_id", "bank_account_id" });

            migrationBuilder.CreateIndex(
                name: "ix_sync_run_accounts_tenant_id_bank_account_id_started_at",
                table: "sync_run_accounts",
                columns: new[] { "tenant_id", "bank_account_id", "started_at" });

            migrationBuilder.CreateIndex(
                name: "ix_sync_run_accounts_tenant_id_sync_run_id",
                table: "sync_run_accounts",
                columns: new[] { "tenant_id", "sync_run_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bank_authorisations");

            migrationBuilder.DropTable(
                name: "bank_connection_accounts");

            migrationBuilder.DropTable(
                name: "sync_run_accounts");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_sync_runs_tenant_id_id",
                table: "sync_runs");

            migrationBuilder.DropIndex(
                name: "ix_sync_runs_status_lease_until",
                table: "sync_runs");

            migrationBuilder.DropIndex(
                name: "ix_eb_applications_tenant_id_eb_app_id",
                table: "eb_applications");

            migrationBuilder.DropColumn(
                name: "attempt",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "lease_until",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "requested_by_user_id",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "tx_skipped",
                table: "sync_runs");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "eb_applications");

            migrationBuilder.DropColumn(
                name: "public_certificate_pem",
                table: "eb_applications");

            migrationBuilder.DropColumn(
                name: "validated_at",
                table: "eb_applications");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "bank_connections");

            migrationBuilder.DropColumn(
                name: "psu_type",
                table: "bank_connections");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "bank_accounts");

            migrationBuilder.AlterColumn<string>(
                name: "eb_app_id",
                table: "eb_applications",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_eb_applications_tenant_id_eb_app_id",
                table: "eb_applications",
                columns: new[] { "tenant_id", "eb_app_id" },
                unique: true);
        }
    }
}
