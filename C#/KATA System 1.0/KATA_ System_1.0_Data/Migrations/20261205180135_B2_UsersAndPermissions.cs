using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace KATASystem_1_0_Data.Migrations
{
    /// <inheritdoc />
    public partial class B2_UsersAndPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    MustChangePassword = table.Column<bool>(type: "bit", nullable: false),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FailedLoginCount = table.Column<int>(type: "int", nullable: false),
                    LockedUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    ScreenKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CanView = table.Column<bool>(type: "bit", nullable: false),
                    CanAdd = table.Column<bool>(type: "bit", nullable: false),
                    CanEdit = table.Column<bool>(type: "bit", nullable: false),
                    CanDelete = table.Column<bool>(type: "bit", nullable: false),
                    CanPrint = table.Column<bool>(type: "bit", nullable: false),
                    CanPost = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserRoles",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    RoleId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_UserRoles_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserRoles_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "Description", "IsSystem", "Name" },
                values: new object[] { 1, "كل الصلاحيات", true, "مدير النظام" });

            migrationBuilder.InsertData(
                table: "Users",
                columns: new[] { "Id", "CreatedAt", "FailedLoginCount", "FullName", "IsActive", "LastLoginAt", "LockedUntil", "MustChangePassword", "PasswordHash", "Phone", "UserName" },
                values: new object[] { 1, new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), 0, "مدير النظام", true, null, null, true, "PBKDF2$100000$S0FUQVNZU1RTQUxUMDEyMw==$VW0eplQU6LYdoPgzl7O5nqNzgGsFkX1IO+gmPcHuWc4=", null, "admin" });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "Id", "CanAdd", "CanDelete", "CanEdit", "CanPost", "CanPrint", "CanView", "RoleId", "ScreenKey" },
                values: new object[,]
                {
                    { 1, true, true, true, true, true, true, 1, "Purchases.AddSupplier" },
                    { 2, true, true, true, true, true, true, 1, "Purchases.SuppliersManagement" },
                    { 3, true, true, true, true, true, true, 1, "Purchases.PurchaseInvoice" },
                    { 4, true, true, true, true, true, true, 1, "Purchases.PurchaseReturn" },
                    { 5, true, true, true, true, true, true, 1, "Purchases.Management" },
                    { 6, true, true, true, true, true, true, 1, "Purchases.Reports" },
                    { 7, true, true, true, true, true, true, 1, "Warehouse.Warehouses" },
                    { 8, true, true, true, true, true, true, 1, "Warehouse.ItemCard" },
                    { 9, true, true, true, true, true, true, 1, "Warehouse.StockBalance" },
                    { 10, true, true, true, true, true, true, 1, "Warehouse.InventoryCount" },
                    { 11, true, true, true, true, true, true, 1, "Warehouse.StockTransfer" },
                    { 12, true, true, true, true, true, true, 1, "Warehouse.ItemsManagement" },
                    { 13, true, true, true, true, true, true, 1, "Warehouse.Reports" },
                    { 14, true, true, true, true, true, true, 1, "Sales.AddCustomer" },
                    { 15, true, true, true, true, true, true, 1, "Sales.CustomersManagement" },
                    { 16, true, true, true, true, true, true, 1, "Sales.SalesInvoice" },
                    { 17, true, true, true, true, true, true, 1, "Sales.QuickSale" },
                    { 18, true, true, true, true, true, true, 1, "Sales.SalesReturn" },
                    { 19, true, true, true, true, true, true, 1, "Sales.Management" },
                    { 20, true, true, true, true, true, true, 1, "Sales.Reports" },
                    { 21, true, true, true, true, true, true, 1, "Accounting.ChartOfAccounts" },
                    { 22, true, true, true, true, true, true, 1, "Accounting.JournalEntry" },
                    { 23, true, true, true, true, true, true, 1, "Accounting.PaymentVoucher" },
                    { 24, true, true, true, true, true, true, 1, "Accounting.JournalPosting" },
                    { 25, true, true, true, true, true, true, 1, "Accounting.DocumentsPosting" },
                    { 26, true, true, true, true, true, true, 1, "Accounting.StockPosting" },
                    { 27, true, true, true, true, true, true, 1, "Accounting.FinancialReports" },
                    { 28, true, true, true, true, true, true, 1, "Settings.General" },
                    { 29, true, true, true, true, true, true, 1, "Settings.Initialization" },
                    { 30, true, true, true, true, true, true, 1, "Settings.Accounting" },
                    { 31, true, true, true, true, true, true, 1, "Settings.Warehouse" },
                    { 32, true, true, true, true, true, true, 1, "Settings.SalesPurchases" },
                    { 33, true, true, true, true, true, true, 1, "Settings.UsersPermissions" },
                    { 34, true, true, true, true, true, true, 1, "Settings.AuditLog" },
                    { 35, true, true, true, true, true, true, 1, "Database.Connection" },
                    { 36, true, true, true, true, true, true, 1, "Database.Maintenance" },
                    { 37, true, true, true, true, true, true, 1, "Backup.BackupRestore" },
                    { 38, true, true, true, true, true, true, 1, "Backup.Settings" }
                });

            migrationBuilder.InsertData(
                table: "UserRoles",
                columns: new[] { "RoleId", "UserId" },
                values: new object[] { 1, 1 });

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_RoleId_ScreenKey",
                table: "RolePermissions",
                columns: new[] { "RoleId", "ScreenKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Name",
                table: "Roles",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_RoleId",
                table: "UserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_UserName",
                table: "Users",
                column: "UserName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RolePermissions");

            migrationBuilder.DropTable(
                name: "UserRoles");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
