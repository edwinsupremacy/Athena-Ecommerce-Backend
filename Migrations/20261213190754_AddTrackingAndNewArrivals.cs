using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AthenaEcommerce_website.Migrations
{
    /// <inheritdoc />
    public partial class AddTrackingAndNewArrivals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FulfillmentStage",
                table: "Order",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Item",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FulfillmentStage",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Item");
        }
    }
}
