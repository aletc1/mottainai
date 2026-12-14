using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class INV6Funnel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "price",
                table: "market_fundamental_snapshots",
                type: "numeric(20,8)",
                precision: 20,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "price_at",
                table: "market_fundamental_snapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "funnel_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    refresh_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    as_of = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    previous_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    params_hash = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    params_version = table.Column<int>(type: "integer", nullable: false),
                    @params = table.Column<string>(name: "params", type: "jsonb", nullable: false),
                    fundamentals_as_of = table.Column<string>(type: "jsonb", nullable: false),
                    prices_as_of = table.Column<string>(type: "jsonb", nullable: false),
                    counts = table.Column<string>(type: "jsonb", nullable: false),
                    evaluated = table.Column<int>(type: "integer", nullable: false),
                    scored = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_funnel_runs", x => x.id);
                    table.ForeignKey(
                        name: "fk_funnel_runs_funnel_runs_previous_run_id",
                        column: x => x.previous_run_id,
                        principalTable: "funnel_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "focus_changes",
                columns: table => new
                {
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    change = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    previous_rank = table.Column<int>(type: "integer", nullable: true),
                    new_rank = table.Column<int>(type: "integer", nullable: true),
                    new_stage = table.Column<int>(type: "integer", nullable: true),
                    reason = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    reason_detail = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_focus_changes", x => new { x.run_id, x.scope, x.instrument_id });
                    table.ForeignKey(
                        name: "fk_focus_changes_funnel_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "funnel_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_focus_changes_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "funnel_evaluations",
                columns: table => new
                {
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    region = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    sector_key = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    industry_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    classification_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    stage = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    failed_rule = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    failed_value = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    quality = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    fcf_yield = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    ev_ebitda = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    net_debt_ebitda = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    share_growth = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    pe = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    fcf_cv = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    quality_pct = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    fcf_yield_pct = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    ev_ebitda_pct = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    price_pct = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    score = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    peer_level = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    global_rank = table.Column<int>(type: "integer", nullable: true),
                    valuation = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_funnel_evaluations", x => new { x.run_id, x.instrument_id });
                    table.ForeignKey(
                        name: "fk_funnel_evaluations_funnel_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "funnel_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_funnel_evaluations_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "funnel_metrics",
                columns: table => new
                {
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    metrics = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_funnel_metrics", x => new { x.run_id, x.instrument_id });
                    table.ForeignKey(
                        name: "fk_funnel_metrics_funnel_evaluations_run_id_instrument_id",
                        columns: x => new { x.run_id, x.instrument_id },
                        principalTable: "funnel_evaluations",
                        principalColumns: new[] { "run_id", "instrument_id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_focus_changes_instrument_id_scope_run_id",
                table: "focus_changes",
                columns: new[] { "instrument_id", "scope", "run_id" });

            migrationBuilder.CreateIndex(
                name: "ix_funnel_evaluations_instrument_id_run_id",
                table: "funnel_evaluations",
                columns: new[] { "instrument_id", "run_id" });

            migrationBuilder.CreateIndex(
                name: "ix_funnel_evaluations_run_id_global_rank",
                table: "funnel_evaluations",
                columns: new[] { "run_id", "global_rank" });

            migrationBuilder.CreateIndex(
                name: "ix_funnel_evaluations_run_id_industry_key_global_rank",
                table: "funnel_evaluations",
                columns: new[] { "run_id", "industry_key", "global_rank" });

            migrationBuilder.CreateIndex(
                name: "ix_funnel_evaluations_run_id_region_global_rank",
                table: "funnel_evaluations",
                columns: new[] { "run_id", "region", "global_rank" });

            migrationBuilder.CreateIndex(
                name: "ix_funnel_evaluations_run_id_sector_key_global_rank",
                table: "funnel_evaluations",
                columns: new[] { "run_id", "sector_key", "global_rank" });

            migrationBuilder.CreateIndex(
                name: "ix_funnel_runs_as_of",
                table: "funnel_runs",
                column: "as_of");

            migrationBuilder.CreateIndex(
                name: "ix_funnel_runs_previous_run_id",
                table: "funnel_runs",
                column: "previous_run_id");

            migrationBuilder.CreateIndex(
                name: "ux_funnel_runs_refresh_run",
                table: "funnel_runs",
                column: "refresh_run_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "focus_changes");

            migrationBuilder.DropTable(
                name: "funnel_metrics");

            migrationBuilder.DropTable(
                name: "funnel_evaluations");

            migrationBuilder.DropTable(
                name: "funnel_runs");

            migrationBuilder.DropColumn(
                name: "price",
                table: "market_fundamental_snapshots");

            migrationBuilder.DropColumn(
                name: "price_at",
                table: "market_fundamental_snapshots");
        }
    }
}
