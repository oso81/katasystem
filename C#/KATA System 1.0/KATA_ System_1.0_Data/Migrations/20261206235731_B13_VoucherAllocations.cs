using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KATASystem_1_0_Data.Migrations
{
    /// <inheritdoc />
    public partial class B13_VoucherAllocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "Vouchers",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "Vouchers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReversalJournalEntryId",
                table: "Vouchers",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "VoucherAllocations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    VoucherId = table.Column<int>(type: "int", nullable: false),
                    SalesInvoiceId = table.Column<int>(type: "int", nullable: true),
                    PurchaseInvoiceId = table.Column<int>(type: "int", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VoucherAllocations", x => x.Id);
                    table.CheckConstraint("CK_VoucherAllocations_OneInvoice", "([SalesInvoiceId] IS NOT NULL AND [PurchaseInvoiceId] IS NULL) OR ([SalesInvoiceId] IS NULL AND [PurchaseInvoiceId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_VoucherAllocations_PurchaseInvoices_PurchaseInvoiceId",
                        column: x => x.PurchaseInvoiceId,
                        principalTable: "PurchaseInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VoucherAllocations_SalesInvoices_SalesInvoiceId",
                        column: x => x.SalesInvoiceId,
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VoucherAllocations_Vouchers_VoucherId",
                        column: x => x.VoucherId,
                        principalTable: "Vouchers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vouchers_ReversalJournalEntryId",
                table: "Vouchers",
                column: "ReversalJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_VoucherAllocations_PurchaseInvoiceId",
                table: "VoucherAllocations",
                column: "PurchaseInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_VoucherAllocations_SalesInvoiceId",
                table: "VoucherAllocations",
                column: "SalesInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_VoucherAllocations_VoucherId",
                table: "VoucherAllocations",
                column: "VoucherId");

            migrationBuilder.AddForeignKey(
                name: "FK_Vouchers_JournalEntries_ReversalJournalEntryId",
                table: "Vouchers",
                column: "ReversalJournalEntryId",
                principalTable: "JournalEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Vouchers_JournalEntries_ReversalJournalEntryId",
                table: "Vouchers");

            migrationBuilder.DropTable(
                name: "VoucherAllocations");

            migrationBuilder.DropIndex(
                name: "IX_Vouchers_ReversalJournalEntryId",
                table: "Vouchers");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "Vouchers");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "Vouchers");

            migrationBuilder.DropColumn(
                name: "ReversalJournalEntryId",
                table: "Vouchers");
        }
    }
}
