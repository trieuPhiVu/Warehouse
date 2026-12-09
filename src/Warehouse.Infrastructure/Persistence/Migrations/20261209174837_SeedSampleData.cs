using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Warehouse.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeedSampleData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "articles",
                columns: new[] { "id", "name", "number" },
                values: new object[,]
                {
                    { new Guid("22222222-0000-0000-0000-000000200101"), "Naturjoghurt 500 g", "200101" },
                    { new Guid("22222222-0000-0000-0000-000000200102"), "Vollmilch 1 l", "200102" },
                    { new Guid("22222222-0000-0000-0000-000000200201"), "Weizenmehl Type 405, 1 kg", "200201" },
                    { new Guid("22222222-0000-0000-0000-000000200202"), "Haferflocken 500 g", "200202" },
                    { new Guid("22222222-0000-0000-0000-000000200301"), "Butter 250 g", "200301" }
                });

            migrationBuilder.InsertData(
                table: "suppliers",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("11111111-0000-0000-0000-000000000001"), "Molkerei Weidenhof GmbH" },
                    { new Guid("11111111-0000-0000-0000-000000000002"), "Mühle Rheintal GmbH" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "articles",
                keyColumn: "id",
                keyValue: new Guid("22222222-0000-0000-0000-000000200101"));

            migrationBuilder.DeleteData(
                table: "articles",
                keyColumn: "id",
                keyValue: new Guid("22222222-0000-0000-0000-000000200102"));

            migrationBuilder.DeleteData(
                table: "articles",
                keyColumn: "id",
                keyValue: new Guid("22222222-0000-0000-0000-000000200201"));

            migrationBuilder.DeleteData(
                table: "articles",
                keyColumn: "id",
                keyValue: new Guid("22222222-0000-0000-0000-000000200202"));

            migrationBuilder.DeleteData(
                table: "articles",
                keyColumn: "id",
                keyValue: new Guid("22222222-0000-0000-0000-000000200301"));

            migrationBuilder.DeleteData(
                table: "suppliers",
                keyColumn: "id",
                keyValue: new Guid("11111111-0000-0000-0000-000000000001"));

            migrationBuilder.DeleteData(
                table: "suppliers",
                keyColumn: "id",
                keyValue: new Guid("11111111-0000-0000-0000-000000000002"));
        }
    }
}
