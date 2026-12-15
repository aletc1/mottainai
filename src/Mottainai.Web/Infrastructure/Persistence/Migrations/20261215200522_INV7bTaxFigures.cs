using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class INV7bTaxFigures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "income_tax_expense",
                table: "market_fundamental_years",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "pretax_income",
                table: "market_fundamental_years",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            // The two figures are new, and an official source reads what it has already read only on its own schedule: make the SEC's bulk pass due again (the next night reads
            // every company, resuming across nights inside the time budget) and the ESEF reports read again (the phase's own budget and order apply, biggest linked companies first). A report that stored its
            // figures but found no notes text carries the code 'no-notes' and is the latest report of a company linked to a stock: the ones the pages show, so they are included.
            // Global reference data only (ADR 0017); a run that adds a figure to a stored filing replaces that version and keeps the old row as history.
            migrationBuilder.Sql("UPDATE official_source_state SET bulk_read_at = NULL, bulk_started_at = NULL WHERE source = 'sec';");
            migrationBuilder.Sql("UPDATE official_reports SET read_at = NULL, attempts = 0, last_error_code = NULL WHERE read_at IS NOT NULL AND (last_error_code IS NULL OR last_error_code = 'no-notes');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "income_tax_expense",
                table: "market_fundamental_years");

            migrationBuilder.DropColumn(
                name: "pretax_income",
                table: "market_fundamental_years");
        }
    }
}
