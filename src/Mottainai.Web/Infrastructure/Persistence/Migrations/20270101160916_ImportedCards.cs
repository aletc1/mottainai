using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ImportedCards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "card_account_id",
                table: "transactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "bank_connection_id",
                table: "bank_accounts",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<DateOnly>(
                name: "charges_ignored_from",
                table: "bank_accounts",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "purchases_from",
                table: "bank_accounts",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "settlement_account_id",
                table: "bank_accounts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "settlement_text",
                table: "bank_accounts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_transactions_tenant_id_card_account_id",
                table: "transactions",
                columns: new[] { "tenant_id", "card_account_id" },
                filter: "card_account_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_bank_accounts_tenant_id_settlement_account_id",
                table: "bank_accounts",
                columns: new[] { "tenant_id", "settlement_account_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_bank_accounts_bank_accounts_tenant_id_settlement_account_id",
                table: "bank_accounts",
                columns: new[] { "tenant_id", "settlement_account_id" },
                principalTable: "bank_accounts",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_transactions_bank_accounts_tenant_id_card_account_id",
                table: "transactions",
                columns: new[] { "tenant_id", "card_account_id" },
                principalTable: "bank_accounts",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_bank_accounts_bank_accounts_tenant_id_settlement_account_id",
                table: "bank_accounts");

            migrationBuilder.DropForeignKey(
                name: "fk_transactions_bank_accounts_tenant_id_card_account_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "ix_transactions_tenant_id_card_account_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "ix_bank_accounts_tenant_id_settlement_account_id",
                table: "bank_accounts");

            migrationBuilder.DropColumn(
                name: "card_account_id",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "charges_ignored_from",
                table: "bank_accounts");

            migrationBuilder.DropColumn(
                name: "purchases_from",
                table: "bank_accounts");

            migrationBuilder.DropColumn(
                name: "settlement_account_id",
                table: "bank_accounts");

            migrationBuilder.DropColumn(
                name: "settlement_text",
                table: "bank_accounts");

            migrationBuilder.AlterColumn<Guid>(
                name: "bank_connection_id",
                table: "bank_accounts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
