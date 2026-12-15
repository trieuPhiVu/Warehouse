using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Warehouse.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGoodsIssues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "receipt_id",
                table: "stock_movements",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "issue_id",
                table: "stock_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "type",
                table: "stock_movements",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Receipt");

            migrationBuilder.CreateTable(
                name: "goods_issues",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_name = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_goods_issues", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "goods_issue_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    article_id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    best_before_date = table.Column<DateOnly>(type: "date", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    issue_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_goods_issue_lines", x => x.id);
                    table.CheckConstraint("ck_goods_issue_lines_quantity", "quantity > 0");
                    table.ForeignKey(
                        name: "fk_goods_issue_lines_articles_article_id",
                        column: x => x.article_id,
                        principalTable: "articles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_goods_issue_lines_goods_issues_issue_id",
                        column: x => x.issue_id,
                        principalTable: "goods_issues",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_issue_id_article_id_batch_number",
                table: "stock_movements",
                columns: new[] { "issue_id", "article_id", "batch_number" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_stock_movements_one_source",
                table: "stock_movements",
                sql: "(type = 'Receipt' AND receipt_id IS NOT NULL AND issue_id IS NULL) OR (type = 'Issue' AND issue_id IS NOT NULL AND receipt_id IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_goods_issue_lines_article_id",
                table: "goods_issue_lines",
                column: "article_id");

            migrationBuilder.CreateIndex(
                name: "ix_goods_issue_lines_issue_id",
                table: "goods_issue_lines",
                column: "issue_id");

            migrationBuilder.AddForeignKey(
                name: "fk_stock_movements_goods_issues_issue_id",
                table: "stock_movements",
                column: "issue_id",
                principalTable: "goods_issues",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_stock_movements_goods_issues_issue_id",
                table: "stock_movements");

            migrationBuilder.DropTable(
                name: "goods_issue_lines");

            migrationBuilder.DropTable(
                name: "goods_issues");

            migrationBuilder.DropIndex(
                name: "ix_stock_movements_issue_id_article_id_batch_number",
                table: "stock_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_stock_movements_one_source",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "issue_id",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "type",
                table: "stock_movements");

            migrationBuilder.AlterColumn<Guid>(
                name: "receipt_id",
                table: "stock_movements",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
