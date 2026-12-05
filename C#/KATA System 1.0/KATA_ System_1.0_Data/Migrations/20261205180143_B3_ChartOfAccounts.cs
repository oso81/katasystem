using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace KATASystem_1_0_Data.Migrations
{
    /// <inheritdoc />
    public partial class B3_ChartOfAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Accounts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AccountNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ParentId = table.Column<int>(type: "int", nullable: true),
                    Level = table.Column<int>(type: "int", nullable: false),
                    AccountType = table.Column<int>(type: "int", nullable: false),
                    Category = table.Column<int>(type: "int", nullable: false),
                    FinalReport = table.Column<int>(type: "int", nullable: false),
                    Nature = table.Column<int>(type: "int", nullable: false),
                    CurrencyId = table.Column<int>(type: "int", nullable: true),
                    MinBalance = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    MaxBalance = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    OpeningBalance = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    IsSuspended = table.Column<bool>(type: "bit", nullable: false),
                    IsLinked = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Accounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Accounts_Accounts_ParentId",
                        column: x => x.ParentId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Accounts_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AccountingSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CashAccountId = table.Column<int>(type: "int", nullable: true),
                    BankAccountId = table.Column<int>(type: "int", nullable: true),
                    CustomersAccountId = table.Column<int>(type: "int", nullable: true),
                    SuppliersAccountId = table.Column<int>(type: "int", nullable: true),
                    InventoryAccountId = table.Column<int>(type: "int", nullable: true),
                    SalesAccountId = table.Column<int>(type: "int", nullable: true),
                    SalesReturnAccountId = table.Column<int>(type: "int", nullable: true),
                    SalesDiscountAccountId = table.Column<int>(type: "int", nullable: true),
                    PurchaseDiscountAccountId = table.Column<int>(type: "int", nullable: true),
                    CostOfGoodsSoldAccountId = table.Column<int>(type: "int", nullable: true),
                    InputTaxAccountId = table.Column<int>(type: "int", nullable: true),
                    OutputTaxAccountId = table.Column<int>(type: "int", nullable: true),
                    InventoryAdjustmentAccountId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountingSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_BankAccountId",
                        column: x => x.BankAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_CashAccountId",
                        column: x => x.CashAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_CostOfGoodsSoldAccountId",
                        column: x => x.CostOfGoodsSoldAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_CustomersAccountId",
                        column: x => x.CustomersAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_InputTaxAccountId",
                        column: x => x.InputTaxAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_InventoryAccountId",
                        column: x => x.InventoryAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_InventoryAdjustmentAccountId",
                        column: x => x.InventoryAdjustmentAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_OutputTaxAccountId",
                        column: x => x.OutputTaxAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_PurchaseDiscountAccountId",
                        column: x => x.PurchaseDiscountAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_SalesAccountId",
                        column: x => x.SalesAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_SalesDiscountAccountId",
                        column: x => x.SalesDiscountAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_SalesReturnAccountId",
                        column: x => x.SalesReturnAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountingSettings_Accounts_SuppliersAccountId",
                        column: x => x.SuppliersAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Accounts",
                columns: new[] { "Id", "AccountNumber", "AccountType", "Category", "CreatedAt", "CurrencyId", "FinalReport", "IsLinked", "IsSuspended", "Level", "MaxBalance", "MinBalance", "Name", "Nature", "OpeningBalance", "ParentId" },
                values: new object[,]
                {
                    { 1, "1", 1, 1, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 1, 0m, 0m, "الأصول", 1, 0m, null },
                    { 9, "2", 1, 2, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 1, 0m, 0m, "الخصوم", 2, 0m, null },
                    { 14, "3", 1, 3, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 1, 0m, 0m, "حقوق الملكية", 2, 0m, null },
                    { 17, "4", 1, 4, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 2, false, false, 1, 0m, 0m, "الإيرادات", 2, 0m, null },
                    { 21, "5", 1, 5, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 2, false, false, 1, 0m, 0m, "المصروفات", 1, 0m, null },
                    { 2, "11", 1, 1, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 2, 0m, 0m, "الأصول المتداولة", 1, 0m, 1 },
                    { 8, "12", 1, 1, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 2, 0m, 0m, "الأصول الثابتة", 1, 0m, 1 },
                    { 10, "21", 1, 2, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 2, 0m, 0m, "الخصوم المتداولة", 2, 0m, 9 },
                    { 15, "3101", 2, 3, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 2, 0m, 0m, "رأس المال", 2, 0m, 14 },
                    { 16, "3102", 2, 3, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 2, 0m, 0m, "الأرباح المحتجزة", 2, 0m, 14 },
                    { 18, "4101", 2, 4, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 2, false, false, 2, 0m, 0m, "المبيعات", 2, 0m, 17 },
                    { 19, "4102", 2, 4, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 2, false, false, 2, 0m, 0m, "مردودات المبيعات", 1, 0m, 17 },
                    { 20, "4103", 2, 4, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 2, false, false, 2, 0m, 0m, "الخصم المكتسب", 2, 0m, 17 },
                    { 22, "5101", 2, 5, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 2, false, false, 2, 0m, 0m, "تكلفة البضاعة المباعة", 1, 0m, 21 },
                    { 23, "5102", 2, 5, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 2, false, false, 2, 0m, 0m, "الخصم المسموح به", 1, 0m, 21 },
                    { 24, "5103", 2, 5, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 2, false, false, 2, 0m, 0m, "مصروفات عمومية وإدارية", 1, 0m, 21 },
                    { 25, "5104", 2, 5, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 2, false, false, 2, 0m, 0m, "فروقات الجرد", 1, 0m, 21 },
                    { 3, "1101", 2, 1, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 3, 0m, 0m, "الصندوق", 1, 0m, 2 },
                    { 4, "1102", 2, 1, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 3, 0m, 0m, "البنك", 1, 0m, 2 },
                    { 5, "1103", 2, 1, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 3, 0m, 0m, "العملاء", 1, 0m, 2 },
                    { 6, "1104", 2, 1, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 3, 0m, 0m, "المخزون", 1, 0m, 2 },
                    { 7, "1105", 2, 1, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 3, 0m, 0m, "ضريبة المدخلات", 1, 0m, 2 },
                    { 11, "2101", 2, 2, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 3, 0m, 0m, "الموردون", 2, 0m, 10 },
                    { 12, "2102", 2, 2, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 3, 0m, 0m, "ضريبة المخرجات", 2, 0m, 10 },
                    { 13, "2103", 2, 2, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, false, false, 3, 0m, 0m, "مصروفات مستحقة", 2, 0m, 10 }
                });

            migrationBuilder.InsertData(
                table: "AccountingSettings",
                columns: new[] { "Id", "BankAccountId", "CashAccountId", "CostOfGoodsSoldAccountId", "CustomersAccountId", "InputTaxAccountId", "InventoryAccountId", "InventoryAdjustmentAccountId", "OutputTaxAccountId", "PurchaseDiscountAccountId", "SalesAccountId", "SalesDiscountAccountId", "SalesReturnAccountId", "SuppliersAccountId" },
                values: new object[] { 1, 4, 3, 22, 5, 7, 6, 25, 12, 20, 18, 23, 19, 11 });

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_BankAccountId",
                table: "AccountingSettings",
                column: "BankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_CashAccountId",
                table: "AccountingSettings",
                column: "CashAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_CostOfGoodsSoldAccountId",
                table: "AccountingSettings",
                column: "CostOfGoodsSoldAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_CustomersAccountId",
                table: "AccountingSettings",
                column: "CustomersAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_InputTaxAccountId",
                table: "AccountingSettings",
                column: "InputTaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_InventoryAccountId",
                table: "AccountingSettings",
                column: "InventoryAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_InventoryAdjustmentAccountId",
                table: "AccountingSettings",
                column: "InventoryAdjustmentAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_OutputTaxAccountId",
                table: "AccountingSettings",
                column: "OutputTaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_PurchaseDiscountAccountId",
                table: "AccountingSettings",
                column: "PurchaseDiscountAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_SalesAccountId",
                table: "AccountingSettings",
                column: "SalesAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_SalesDiscountAccountId",
                table: "AccountingSettings",
                column: "SalesDiscountAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_SalesReturnAccountId",
                table: "AccountingSettings",
                column: "SalesReturnAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountingSettings_SuppliersAccountId",
                table: "AccountingSettings",
                column: "SuppliersAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_AccountNumber",
                table: "Accounts",
                column: "AccountNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_CurrencyId",
                table: "Accounts",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_ParentId",
                table: "Accounts",
                column: "ParentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountingSettings");

            migrationBuilder.DropTable(
                name: "Accounts");
        }
    }
}
