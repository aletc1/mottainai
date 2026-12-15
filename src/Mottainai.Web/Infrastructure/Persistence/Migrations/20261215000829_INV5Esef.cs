using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class INV5Esef : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "index_cursor_at",
                table: "official_source_state",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "official_reports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    period_end = table.Column<DateOnly>(type: "date", nullable: false),
                    added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    json_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    report_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    last_error_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_official_reports", x => x.id);
                    table.ForeignKey(
                        name: "fk_official_reports_official_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "official_companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_official_reports_company_id_period_end",
                table: "official_reports",
                columns: new[] { "company_id", "period_end" });

            migrationBuilder.CreateIndex(
                name: "ix_official_reports_read_at",
                table: "official_reports",
                column: "read_at");

            migrationBuilder.CreateIndex(
                name: "ux_official_reports_report_id",
                table: "official_reports",
                column: "report_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "official_reports");

            migrationBuilder.DropColumn(
                name: "index_cursor_at",
                table: "official_source_state");
        }
    }
}
