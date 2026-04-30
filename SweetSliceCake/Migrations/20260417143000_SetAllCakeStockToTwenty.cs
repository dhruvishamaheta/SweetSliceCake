using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SweetSliceCake.Data;

#nullable disable

namespace SweetSliceCake.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260417143000_SetAllCakeStockToTwenty")]
    public partial class SetAllCakeStockToTwenty : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [Cakes] SET [StockQuantity] = 20;");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
