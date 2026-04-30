using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SweetSliceCake.Migrations
{
    public partial class AddOfferApplicableType : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApplicableType",
                table: "Offers",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "All Cakes");

            migrationBuilder.Sql("UPDATE [Offers] SET [ApplicableType] = N'Chocolate Cakes' WHERE [CouponCode] = N'CHOCO20';");
            migrationBuilder.Sql("UPDATE [Offers] SET [ApplicableType] = N'Wedding Cakes' WHERE [CouponCode] = N'WED15';");
            migrationBuilder.Sql("UPDATE [Offers] SET [ApplicableType] = N'Birthday Cakes' WHERE [CouponCode] = N'CUP10';");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApplicableType",
                table: "Offers");
        }
    }
}