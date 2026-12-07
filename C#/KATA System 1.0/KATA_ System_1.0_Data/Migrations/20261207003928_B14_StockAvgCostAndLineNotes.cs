using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KATASystem_1_0_Data.Migrations
{
    /// <inheritdoc />
    public partial class B14_StockAvgCostAndLineNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "StockTransferLines",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AverageCost",
                table: "StockBalances",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "InventoryCountLines",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            // تعبئة متوسط التكلفة المخزن من الحركات القديمة: (قيمة الشراء والافتتاحي - قيمة مرتجع الشراء) / الكمية، لكل صنف
            migrationBuilder.Sql(@"
UPDATE b SET AverageCost = ROUND(x.Val / x.Qty, 6)
FROM StockBalances b
JOIN (
    SELECT ItemId,
           SUM(CASE WHEN MovementType IN (1, 8) THEN Quantity * UnitCost WHEN MovementType = 2 THEN -Quantity * UnitCost ELSE 0 END) AS Val,
           SUM(CASE WHEN MovementType IN (1, 8) THEN Quantity WHEN MovementType = 2 THEN -Quantity ELSE 0 END) AS Qty
    FROM StockMovements GROUP BY ItemId
) x ON x.ItemId = b.ItemId
WHERE x.Qty > 0 AND x.Val > 0 AND b.Quantity > 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Notes",
                table: "StockTransferLines");

            migrationBuilder.DropColumn(
                name: "AverageCost",
                table: "StockBalances");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "InventoryCountLines");
        }
    }
}
