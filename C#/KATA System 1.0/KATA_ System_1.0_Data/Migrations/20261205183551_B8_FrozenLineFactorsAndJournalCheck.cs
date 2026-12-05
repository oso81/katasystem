using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KATASystem_1_0_Data.Migrations
{
    /// <inheritdoc />
    public partial class B8_FrozenLineFactorsAndJournalCheck : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BaseQuantity",
                table: "SalesReturnLines",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ConversionFactor",
                table: "SalesReturnLines",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "SalesReturnLines",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseQuantity",
                table: "SalesInvoiceLines",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ConversionFactor",
                table: "SalesInvoiceLines",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseQuantity",
                table: "PurchaseReturnLines",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ConversionFactor",
                table: "PurchaseReturnLines",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "PurchaseReturnLines",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseQuantity",
                table: "PurchaseInvoiceLines",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ConversionFactor",
                table: "PurchaseInvoiceLines",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "PurchaseInvoiceLines",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddCheckConstraint(
                name: "CK_JournalEntryLines_DebitCredit",
                table: "JournalEntryLines",
                sql: "[DebitLocal] >= 0 AND [CreditLocal] >= 0 AND [DebitForeign] >= 0 AND [CreditForeign] >= 0 AND NOT ([DebitLocal] > 0 AND [CreditLocal] > 0) AND NOT ([DebitForeign] > 0 AND [CreditForeign] > 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_JournalEntryLines_DebitCredit",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "BaseQuantity",
                table: "SalesReturnLines");

            migrationBuilder.DropColumn(
                name: "ConversionFactor",
                table: "SalesReturnLines");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                table: "SalesReturnLines");

            migrationBuilder.DropColumn(
                name: "BaseQuantity",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "ConversionFactor",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "BaseQuantity",
                table: "PurchaseReturnLines");

            migrationBuilder.DropColumn(
                name: "ConversionFactor",
                table: "PurchaseReturnLines");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                table: "PurchaseReturnLines");

            migrationBuilder.DropColumn(
                name: "BaseQuantity",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropColumn(
                name: "ConversionFactor",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                table: "PurchaseInvoiceLines");
        }
    }
}
