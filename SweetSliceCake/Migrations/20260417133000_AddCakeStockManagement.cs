using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SweetSliceCake.Data;

#nullable disable

namespace SweetSliceCake.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260417133000_AddCakeStockManagement")]
    public partial class AddCakeStockManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LowStockThreshold",
                table: "Cakes",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "StockQuantity",
                table: "Cakes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cakes_LowStockThreshold",
                table: "Cakes",
                sql: "[LowStockThreshold] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cakes_StockQuantity",
                table: "Cakes",
                sql: "[StockQuantity] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Cakes_LowStockThreshold",
                table: "Cakes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Cakes_StockQuantity",
                table: "Cakes");

            migrationBuilder.DropColumn(
                name: "LowStockThreshold",
                table: "Cakes");

            migrationBuilder.DropColumn(
                name: "StockQuantity",
                table: "Cakes");
        }
    }
}
