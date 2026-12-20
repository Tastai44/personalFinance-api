using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalFinance.API.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hand-added: create our own schema so no table ever lands in Supabase's
            // API-exposed "public" schema. Tables arrive in later migrations (Users in Phase 2).
            migrationBuilder.EnsureSchema(name: "finance");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty: the migrations history table itself lives in "finance",
            // so dropping the schema here would delete EF's own bookkeeping.
        }
    }
}
