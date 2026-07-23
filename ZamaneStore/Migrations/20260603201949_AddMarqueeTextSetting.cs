using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZamaneStore.Migrations
{
    /// <inheritdoc />
    public partial class AddMarqueeTextSetting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 1,
                column: "UpdatedAt",
                value: new DateTime(2026, 6, 3, 20, 19, 47, 784, DateTimeKind.Utc).AddTicks(8370));

            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 2,
                column: "UpdatedAt",
                value: new DateTime(2026, 6, 3, 20, 19, 47, 784, DateTimeKind.Utc).AddTicks(8373));

            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 3,
                column: "UpdatedAt",
                value: new DateTime(2026, 6, 3, 20, 19, 47, 784, DateTimeKind.Utc).AddTicks(8374));

            migrationBuilder.UpdateData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 4,
                column: "UpdatedAt",
                value: new DateTime(2026, 6, 3, 20, 19, 47, 784, DateTimeKind.Utc).AddTicks(8375));

            migrationBuilder.InsertData(
                table: "StoreSettings",
                columns: new[] { "Id", "Key", "UpdatedAt", "Value" },
                values: new object[] { 5, "MarqueeText", new DateTime(2026, 6, 3, 20, 19, 47, 784, DateTimeKind.Utc).AddTicks(8376), "Time doesn't own you. You own it." });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "StoreSettings",
                keyColumn: "Id",
                keyValue: 5);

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
                column: "UpdatedAt",
                value: new DateTime(2026, 5, 29, 13, 45, 21, 33, DateTimeKind.Utc).AddTicks(7376));
        }
    }
}
