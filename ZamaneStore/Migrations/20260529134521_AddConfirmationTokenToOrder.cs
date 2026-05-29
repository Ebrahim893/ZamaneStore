using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZamaneStore.Migrations
{
    /// <inheritdoc />
    public partial class AddConfirmationTokenToOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ConfirmationToken",
                table: "Orders",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 1,
                column: "UpdatedAt",
                value: new DateTime(2026, 5, 29, 13, 45, 21, 33, DateTimeKind.Utc).AddTicks(7370));

            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 2,
                column: "UpdatedAt",
                value: new DateTime(2026, 5, 29, 13, 45, 21, 33, DateTimeKind.Utc).AddTicks(7374));

            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 3,
                column: "UpdatedAt",
                value: new DateTime(2026, 5, 29, 13, 45, 21, 33, DateTimeKind.Utc).AddTicks(7375));

            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 4,
                columns: new[] { "UpdatedAt", "Value" },
                values: new object[] { new DateTime(2026, 5, 29, 13, 45, 21, 33, DateTimeKind.Utc).AddTicks(7376), "Email: Zamane.eg25@gmail.com We aim to respond within 48 hours." });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConfirmationToken",
                table: "Orders");

            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 1,
                column: "UpdatedAt",
                value: new DateTime(2026, 5, 29, 13, 18, 27, 284, DateTimeKind.Utc).AddTicks(5799));

            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 2,
                column: "UpdatedAt",
                value: new DateTime(2026, 5, 29, 13, 18, 27, 284, DateTimeKind.Utc).AddTicks(5804));

            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 3,
                column: "UpdatedAt",
                value: new DateTime(2026, 5, 29, 13, 18, 27, 284, DateTimeKind.Utc).AddTicks(5806));

            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 4,
                columns: new[] { "UpdatedAt", "Value" },
                values: new object[] { new DateTime(2026, 5, 29, 13, 18, 27, 284, DateTimeKind.Utc).AddTicks(5807), "Email: Zamane.eg25@gmail.com\\nWe aim to respond within 48 hours." });
        }
    }
}
