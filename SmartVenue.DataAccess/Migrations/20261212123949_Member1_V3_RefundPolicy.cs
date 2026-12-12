using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartVenue.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class Member1_V3_RefundPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FullRefundCutoffMinutes",
                table: "VenuePolicies",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PartialRefundPercent",
                table: "VenuePolicies",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RefundPolicyType",
                table: "VenuePolicies",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "CK_VenuePolicies_FullRefundCutoffMinutes_NonNegative",
                table: "VenuePolicies",
                sql: "[FullRefundCutoffMinutes] IS NULL OR [FullRefundCutoffMinutes] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_VenuePolicies_PartialRefundPercent_Range",
                table: "VenuePolicies",
                sql: "[PartialRefundPercent] IS NULL OR ([PartialRefundPercent] >= 0 AND [PartialRefundPercent] <= 100)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_VenuePolicies_FullRefundCutoffMinutes_NonNegative",
                table: "VenuePolicies");

            migrationBuilder.DropCheckConstraint(
                name: "CK_VenuePolicies_PartialRefundPercent_Range",
                table: "VenuePolicies");

            migrationBuilder.DropColumn(
                name: "FullRefundCutoffMinutes",
                table: "VenuePolicies");

            migrationBuilder.DropColumn(
                name: "PartialRefundPercent",
                table: "VenuePolicies");

            migrationBuilder.DropColumn(
                name: "RefundPolicyType",
                table: "VenuePolicies");
        }
    }
}
