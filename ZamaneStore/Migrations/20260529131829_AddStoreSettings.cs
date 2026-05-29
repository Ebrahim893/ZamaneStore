using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ZamaneStore.Migrations
{
    /// <inheritdoc />
    public partial class AddStoreSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StoreSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Key = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreSettings", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "StoreSettings",
                columns: new[] { "Id", "Key", "UpdatedAt", "Value" },
                values: new object[,]
                {
                    { 1, "PrivacyPolicy", new DateTime(2026, 5, 29, 13, 18, 27, 284, DateTimeKind.Utc).AddTicks(5799), "We collect your name, email, shipping address, and phone number to process your orders and improve your experience. Your data is never sold or shared with third parties. We use it to fulfill orders, send updates, and enhance our services." },
                    { 2, "ReturnPolicy", new DateTime(2026, 5, 29, 13, 18, 27, 284, DateTimeKind.Utc).AddTicks(5804), "You may exchange your watch within 2–5 days of delivery. Items must be unworn, with all tags attached and in original packaging. Customized or special-order watches are not eligible for exchange. Return shipping costs are the customer's responsibility." },
                    { 3, "ShippingPolicy", new DateTime(2026, 5, 29, 13, 18, 27, 284, DateTimeKind.Utc).AddTicks(5806), "We currently ship to Cairo only. Estimated delivery time is 10–15 business days. A flat shipping fee of EGP 80 applies to all orders." },
                    { 4, "ContactInfo", new DateTime(2026, 5, 29, 13, 18, 27, 284, DateTimeKind.Utc).AddTicks(5807), "Email: Zamane.eg25@gmail.com\\nWe aim to respond within 48 hours." }
                });

            migrationBuilder.CreateIndex(
                name: "IX_StoreSettings_Key",
                table: "StoreSettings",
                column: "Key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StoreSettings");
        }
    }
}
