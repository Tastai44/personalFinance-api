using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalFinance.API.Migrations
{
    /// <inheritdoc />
    public partial class AddBudgets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "budgets",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    period_start = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_budgets", x => x.id);
                    table.CheckConstraint("ck_budgets_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_budgets_currency", "currency ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("ck_budgets_period_start", "EXTRACT(DAY FROM period_start) = 1");
                    table.ForeignKey(
                        name: "fk_budgets_categories_category_id_user_id",
                        columns: x => new { x.category_id, x.user_id },
                        principalSchema: "finance",
                        principalTable: "categories",
                        principalColumns: new[] { "id", "user_id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_budgets_category_id_user_id",
                schema: "finance",
                table: "budgets",
                columns: new[] { "category_id", "user_id" });

            migrationBuilder.CreateIndex(
                name: "ix_budgets_user_id_period_start_category_id",
                schema: "finance",
                table: "budgets",
                columns: new[] { "user_id", "period_start", "category_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "budgets",
                schema: "finance");
        }
    }
}
