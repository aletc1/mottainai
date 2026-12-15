using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class INV7Checks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "check_reference_rates",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    rate = table.Column<decimal>(type: "numeric(10,6)", precision: 10, scale: 6, nullable: false),
                    label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    as_of = table.Column<DateOnly>(type: "date", nullable: false),
                    set_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_check_reference_rates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "check_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    refresh_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    funnel_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    as_of = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    params_hash = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    params_version = table.Column<int>(type: "integer", nullable: false),
                    @params = table.Column<string>(name: "params", type: "jsonb", nullable: false),
                    reference_rate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reference_rate = table.Column<decimal>(type: "numeric(10,6)", precision: 10, scale: 6, nullable: true),
                    reference_label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    reference_as_of = table.Column<DateOnly>(type: "date", nullable: true),
                    counts = table.Column<string>(type: "jsonb", nullable: false),
                    evaluated = table.Column<int>(type: "integer", nullable: false),
                    changed = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_check_runs", x => x.id);
                    table.ForeignKey(
                        name: "fk_check_runs_funnel_runs_funnel_run_id",
                        column: x => x.funnel_run_id,
                        principalTable: "funnel_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "instrument_check_changes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    check_key = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    from_level = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: true),
                    to_level = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: false),
                    value = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_instrument_check_changes", x => x.id);
                    table.ForeignKey(
                        name: "fk_instrument_check_changes_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "instrument_checks",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    check_key = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    level = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: false),
                    reason = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    detail = table.Column<string>(type: "jsonb", nullable: false),
                    params_version = table.Column<int>(type: "integer", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    as_of = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    computed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_instrument_checks", x => new { x.instrument_id, x.check_key });
                    table.ForeignKey(
                        name: "fk_instrument_checks_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_check_reference_rates_set_at",
                table: "check_reference_rates",
                column: "set_at");

            migrationBuilder.CreateIndex(
                name: "ix_check_runs_as_of",
                table: "check_runs",
                column: "as_of");

            migrationBuilder.CreateIndex(
                name: "ix_check_runs_funnel_run_id",
                table: "check_runs",
                column: "funnel_run_id");

            migrationBuilder.CreateIndex(
                name: "ux_check_runs_refresh_run",
                table: "check_runs",
                column: "refresh_run_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_instrument_check_changes_instrument_id_check_key_at",
                table: "instrument_check_changes",
                columns: new[] { "instrument_id", "check_key", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_instrument_checks_check_key_level",
                table: "instrument_checks",
                columns: new[] { "check_key", "level" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "check_reference_rates");

            migrationBuilder.DropTable(
                name: "check_runs");

            migrationBuilder.DropTable(
                name: "instrument_check_changes");

            migrationBuilder.DropTable(
                name: "instrument_checks");
        }
    }
}
