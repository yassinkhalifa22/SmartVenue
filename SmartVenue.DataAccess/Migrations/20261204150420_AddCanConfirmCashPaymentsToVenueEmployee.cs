using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartVenue.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddCanConfirmCashPaymentsToVenueEmployee : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CanConfirmCashPayments",
                table: "VenueEmployees",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CanConfirmCashPayments",
                table: "VenueEmployees");
        }
    }
}
