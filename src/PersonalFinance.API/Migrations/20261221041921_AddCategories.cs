using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalFinance.API.Migrations
{
    /// <inheritdoc />
    public partial class AddCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "categories",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    color = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    icon = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categories", x => x.id);
                    table.UniqueConstraint("ak_categories_id_user_id", x => new { x.id, x.user_id });
                    table.ForeignKey(
                        name: "fk_categories_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "finance",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_categories_user_id_type_name",
                schema: "finance",
                table: "categories",
                columns: new[] { "user_id", "type", "name" },
                unique: true,
                filter: "is_archived = false");

            // Hand-added data migration: users who registered before this feature get the defaults
            // too. The list is copied here, not read from DefaultCategories, because a migration
            // must keep doing the same thing even when that class changes later.
            migrationBuilder.Sql("""
                INSERT INTO finance.categories
                    (id, user_id, type, name, color, icon, is_default, is_archived, created_at, updated_at)
                SELECT gen_random_uuid(), u.id, d.type, d.name, d.color, d.icon, true, false, now(), now()
                FROM finance.users u
                CROSS JOIN (VALUES
                    ('Income', 'Salary', '#2E7D32', 'briefcase'),
                    ('Income', 'Freelance', '#388E3C', 'laptop'),
                    ('Income', 'Business', '#43A047', 'store'),
                    ('Income', 'Interest', '#00897B', 'percent'),
                    ('Income', 'Gifts', '#00ACC1', 'gift'),
                    ('Income', 'Refunds', '#5E35B1', 'undo'),
                    ('Income', 'Other Income', '#757575', 'plus'),
                    ('Expense', 'Rent', '#C62828', 'home'),
                    ('Expense', 'Groceries', '#EF6C00', 'cart'),
                    ('Expense', 'Dining Out', '#F4511E', 'utensils'),
                    ('Expense', 'Transportation', '#1565C0', 'bus'),
                    ('Expense', 'Utilities', '#F9A825', 'bolt'),
                    ('Expense', 'Entertainment', '#8E24AA', 'film'),
                    ('Expense', 'Education', '#3949AB', 'book'),
                    ('Expense', 'Healthcare', '#D81B60', 'heart'),
                    ('Expense', 'Shopping', '#6D4C41', 'bag'),
                    ('Expense', 'Subscriptions', '#00838F', 'repeat'),
                    ('Expense', 'Insurance', '#546E7A', 'shield'),
                    ('Expense', 'Travel', '#0277BD', 'plane'),
                    ('Expense', 'Other Expenses', '#757575', 'dots')
                ) AS d (type, name, color, icon);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "categories",
                schema: "finance");
        }
    }
}
