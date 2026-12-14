using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class INV5OfficialAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_fundamental_years_current",
                table: "market_fundamental_years");

            migrationBuilder.AddColumn<Guid>(
                name: "official_company_id",
                table: "market_instruments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "official_link_origin",
                table: "market_instruments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "instrument_id",
                table: "market_fundamental_years",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "accession",
                table: "market_fundamental_years",
                type: "character varying(25)",
                maxLength: 25,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "market_fundamental_years",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "date_basis",
                table: "market_fundamental_years",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "figure_notes",
                table: "market_fundamental_years",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "filed_on",
                table: "market_fundamental_years",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "form",
                table: "market_fundamental_years",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "official_companies",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    identifier = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    region = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    sic = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    entity_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    tickers = table.Column<string[]>(type: "text[]", nullable: false),
                    exchange = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    last_annual_form = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    last_annual_filed_on = table.Column<DateOnly>(type: "date", nullable: true),
                    in_universe = table.Column<bool>(type: "boolean", nullable: false),
                    pending_ifrs_map = table.Column<bool>(type: "boolean", nullable: false),
                    size_value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    size_basis = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    size_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    size_eur = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    profile_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    facts_filed_through = table.Column<DateOnly>(type: "date", nullable: true),
                    facts_fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_error_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_official_companies", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "official_source_state",
                columns: table => new
                {
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    bulk_read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    bulk_started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    index_through = table.Column<DateOnly>(type: "date", nullable: true),
                    tickers_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_official_source_state", x => x.source);
                });

            migrationBuilder.CreateTable(
                name: "official_filings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    accession = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    form = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    filed_on = table.Column<DateOnly>(type: "date", nullable: false),
                    period_end = table.Column<DateOnly>(type: "date", nullable: false),
                    document_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    language = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_official_filings", x => x.id);
                    table.ForeignKey(
                        name: "fk_official_filings_official_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "official_companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "filing_sections",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    filing_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ordinal = table.Column<int>(type: "integer", nullable: false),
                    heading = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    estimated_tokens = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_filing_sections", x => x.id);
                    table.ForeignKey(
                        name: "fk_filing_sections_official_filings_filing_id",
                        column: x => x.filing_id,
                        principalTable: "official_filings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_market_instruments_official_company_id",
                table: "market_instruments",
                column: "official_company_id",
                filter: "official_company_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_market_fundamental_years_company_id_fiscal_year_filed_on",
                table: "market_fundamental_years",
                columns: new[] { "company_id", "fiscal_year", "filed_on" });

            migrationBuilder.CreateIndex(
                name: "ux_fundamental_years_company_current",
                table: "market_fundamental_years",
                columns: new[] { "company_id", "fiscal_year", "source" },
                unique: true,
                filter: "superseded_at IS NULL AND company_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_fundamental_years_current",
                table: "market_fundamental_years",
                columns: new[] { "instrument_id", "fiscal_year", "source" },
                unique: true,
                filter: "superseded_at IS NULL AND instrument_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_fundamental_years_owner",
                table: "market_fundamental_years",
                sql: "(instrument_id IS NULL) <> (company_id IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_filing_sections_filing_id_key",
                table: "filing_sections",
                columns: new[] { "filing_id", "key" });

            migrationBuilder.CreateIndex(
                name: "ux_filing_sections_ordinal",
                table: "filing_sections",
                columns: new[] { "filing_id", "ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_official_companies_source_in_universe",
                table: "official_companies",
                columns: new[] { "source", "in_universe" });

            migrationBuilder.CreateIndex(
                name: "ux_official_companies_identifier",
                table: "official_companies",
                columns: new[] { "source", "identifier" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_official_filings_company_id_filed_on",
                table: "official_filings",
                columns: new[] { "company_id", "filed_on" });

            migrationBuilder.CreateIndex(
                name: "ux_official_filings_accession",
                table: "official_filings",
                columns: new[] { "company_id", "accession" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_market_fundamental_years_official_companies_company_id",
                table: "market_fundamental_years",
                column: "company_id",
                principalTable: "official_companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_market_instruments_official_companies_official_company_id",
                table: "market_instruments",
                column: "official_company_id",
                principalTable: "official_companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_market_fundamental_years_official_companies_company_id",
                table: "market_fundamental_years");

            migrationBuilder.DropForeignKey(
                name: "fk_market_instruments_official_companies_official_company_id",
                table: "market_instruments");

            migrationBuilder.DropTable(
                name: "filing_sections");

            migrationBuilder.DropTable(
                name: "official_source_state");

            migrationBuilder.DropTable(
                name: "official_filings");

            migrationBuilder.DropTable(
                name: "official_companies");

            migrationBuilder.DropIndex(
                name: "ix_market_instruments_official_company_id",
                table: "market_instruments");

            migrationBuilder.DropIndex(
                name: "ix_market_fundamental_years_company_id_fiscal_year_filed_on",
                table: "market_fundamental_years");

            migrationBuilder.DropIndex(
                name: "ux_fundamental_years_company_current",
                table: "market_fundamental_years");

            migrationBuilder.DropIndex(
                name: "ux_fundamental_years_current",
                table: "market_fundamental_years");

            migrationBuilder.DropCheckConstraint(
                name: "ck_fundamental_years_owner",
                table: "market_fundamental_years");

            migrationBuilder.DropColumn(
                name: "official_company_id",
                table: "market_instruments");

            migrationBuilder.DropColumn(
                name: "official_link_origin",
                table: "market_instruments");

            migrationBuilder.DropColumn(
                name: "accession",
                table: "market_fundamental_years");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "market_fundamental_years");

            migrationBuilder.DropColumn(
                name: "date_basis",
                table: "market_fundamental_years");

            migrationBuilder.DropColumn(
                name: "figure_notes",
                table: "market_fundamental_years");

            migrationBuilder.DropColumn(
                name: "filed_on",
                table: "market_fundamental_years");

            migrationBuilder.DropColumn(
                name: "form",
                table: "market_fundamental_years");

            migrationBuilder.AlterColumn<Guid>(
                name: "instrument_id",
                table: "market_fundamental_years",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_fundamental_years_current",
                table: "market_fundamental_years",
                columns: new[] { "instrument_id", "fiscal_year", "source" },
                unique: true,
                filter: "superseded_at IS NULL");
        }
    }
}
