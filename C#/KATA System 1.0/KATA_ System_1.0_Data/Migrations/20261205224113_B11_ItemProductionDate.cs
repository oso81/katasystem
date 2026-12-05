using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KATASystem_1_0_Data.Migrations
{
    /// <inheritdoc />
    public partial class B11_ItemProductionDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ProductionDate",
                table: "Items",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProductionDate",
                table: "Items");
        }
    }
}
