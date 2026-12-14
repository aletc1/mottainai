using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class INV4HomeMarketAndFundamentals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "home_mic",
                table: "market_instruments",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "home_mic_origin",
                table: "market_instruments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "issuer_lei",
                table: "market_instruments",
                type: "character(20)",
                fixedLength: true,
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "issuer_origin",
                table: "market_instruments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "region",
                table: "market_instruments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "security_type",
                table: "market_instruments",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "instrument_classifications",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sector_key = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    industry_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    source_label = table.Column<string>(type: "character varying(220)", maxLength: 220, nullable: true),
                    classified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_instrument_classifications", x => x.instrument_id);
                    table.ForeignKey(
                        name: "fk_instrument_classifications_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "market_fundamental_snapshots",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    market_cap = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    market_cap_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    market_cap_eur = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    market_cap_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    market_cap_tried_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    enterprise_value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    trailing_pe = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    financial_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    last_fiscal_year_end = table.Column<DateOnly>(type: "date", nullable: true),
                    last_earnings_date = table.Column<DateOnly>(type: "date", nullable: true),
                    next_earnings_date = table.Column<DateOnly>(type: "date", nullable: true),
                    source_sector = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    source_industry = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_error_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_fundamental_snapshots", x => new { x.instrument_id, x.source });
                    table.ForeignKey(
                        name: "fk_market_fundamental_snapshots_market_instruments_instrument_",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "market_fundamental_years",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fiscal_year = table.Column<int>(type: "integer", nullable: false),
                    period_end = table.Column<DateOnly>(type: "date", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    revenue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    gross_profit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    operating_income = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    ebitda = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    depreciation_amortization = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    net_income = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    eps_diluted = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                    operating_cash_flow = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    capex = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    free_cash_flow = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    total_debt = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    debt_includes_leases = table.Column<bool>(type: "boolean", nullable: false),
                    lease_obligations = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    cash = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    net_debt = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    diluted_shares = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    shares_outstanding = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    dividends_paid = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    total_assets = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    equity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    interest_expense = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    superseded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_fundamental_years", x => x.id);
                    table.ForeignKey(
                        name: "fk_market_fundamental_years_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_market_instruments_issuer_lei",
                table: "market_instruments",
                column: "issuer_lei",
                filter: "issuer_lei IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_market_instruments_region_asset_class_is_active",
                table: "market_instruments",
                columns: new[] { "region", "asset_class", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_instrument_classifications_sector_key_industry_key",
                table: "instrument_classifications",
                columns: new[] { "sector_key", "industry_key" });

            migrationBuilder.CreateIndex(
                name: "ix_market_fundamental_snapshots_market_cap_eur",
                table: "market_fundamental_snapshots",
                column: "market_cap_eur");

            migrationBuilder.CreateIndex(
                name: "ix_market_fundamental_snapshots_source_fetched_at",
                table: "market_fundamental_snapshots",
                columns: new[] { "source", "fetched_at" });

            migrationBuilder.CreateIndex(
                name: "ix_market_fundamental_years_instrument_id_fiscal_year",
                table: "market_fundamental_years",
                columns: new[] { "instrument_id", "fiscal_year" });

            migrationBuilder.CreateIndex(
                name: "ux_fundamental_years_current",
                table: "market_fundamental_years",
                columns: new[] { "instrument_id", "fiscal_year", "source" },
                unique: true,
                filter: "superseded_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "instrument_classifications");

            migrationBuilder.DropTable(
                name: "market_fundamental_snapshots");

            migrationBuilder.DropTable(
                name: "market_fundamental_years");

            migrationBuilder.DropIndex(
                name: "ix_market_instruments_issuer_lei",
                table: "market_instruments");

            migrationBuilder.DropIndex(
                name: "ix_market_instruments_region_asset_class_is_active",
                table: "market_instruments");

            migrationBuilder.DropColumn(
                name: "home_mic",
                table: "market_instruments");

            migrationBuilder.DropColumn(
                name: "home_mic_origin",
                table: "market_instruments");

            migrationBuilder.DropColumn(
                name: "issuer_lei",
                table: "market_instruments");

            migrationBuilder.DropColumn(
                name: "issuer_origin",
                table: "market_instruments");

            migrationBuilder.DropColumn(
                name: "region",
                table: "market_instruments");

            migrationBuilder.DropColumn(
                name: "security_type",
                table: "market_instruments");
        }
    }
}
