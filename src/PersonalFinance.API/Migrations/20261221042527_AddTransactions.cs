using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalFinance.API.Migrations
{
    /// <inheritdoc />
    public partial class AddTransactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "transactions",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    type = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    transaction_date = table.Column<DateOnly>(type: "date", nullable: false),
                    description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    transfer_group_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transactions", x => x.id);
                    table.CheckConstraint("ck_transactions_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_transactions_currency", "currency ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("ck_transactions_transfer_shape", "(type IN ('Income', 'Expense') AND category_id IS NOT NULL AND transfer_group_id IS NULL) OR (type IN ('TransferOut', 'TransferIn') AND category_id IS NULL AND transfer_group_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_transactions_accounts_account_id_user_id",
                        columns: x => new { x.account_id, x.user_id },
                        principalSchema: "finance",
                        principalTable: "accounts",
                        principalColumns: new[] { "id", "user_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transactions_categories_category_id_user_id",
                        columns: x => new { x.category_id, x.user_id },
                        principalSchema: "finance",
                        principalTable: "categories",
                        principalColumns: new[] { "id", "user_id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_transactions_account_id_user_id_transaction_date",
                schema: "finance",
                table: "transactions",
                columns: new[] { "account_id", "user_id", "transaction_date" });

            migrationBuilder.CreateIndex(
                name: "ix_transactions_category_id_user_id_transaction_date",
                schema: "finance",
                table: "transactions",
                columns: new[] { "category_id", "user_id", "transaction_date" });

            migrationBuilder.CreateIndex(
                name: "ix_transactions_transfer_group_id_type",
                schema: "finance",
                table: "transactions",
                columns: new[] { "transfer_group_id", "type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_transactions_user_id_transaction_date",
                schema: "finance",
                table: "transactions",
                columns: new[] { "user_id", "transaction_date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "transactions",
                schema: "finance");
        }
    }
}
