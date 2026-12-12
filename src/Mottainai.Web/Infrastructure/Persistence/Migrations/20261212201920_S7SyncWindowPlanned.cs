using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class S7SyncWindowPlanned : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "bank_calls",
                table: "sync_runs");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "planned_at",
                table: "sync_windows",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "planned_at",
                table: "sync_windows");

            migrationBuilder.AddColumn<int>(
                name: "bank_calls",
                table: "sync_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }
    }
}
