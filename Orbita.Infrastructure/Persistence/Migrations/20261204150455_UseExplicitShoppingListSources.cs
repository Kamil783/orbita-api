using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UseExplicitShoppingListSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "ShoppingLists" IN SHARE ROW EXCLUSIVE MODE;
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "ShoppingLists"
                        WHERE NOT "UsesAccountLedger" OR "IsFromBalance" <> ("AccountId" IS NOT NULL)) THEN
                        RAISE EXCEPTION 'Migrate shopping list payment sources before removing legacy source flags.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShoppingLists_AccountLedger_Source",
                table: "ShoppingLists");

            migrationBuilder.DropColumn(
                name: "IsFromBalance",
                table: "ShoppingLists");

            migrationBuilder.DropColumn(
                name: "UsesAccountLedger",
                table: "ShoppingLists");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsFromBalance",
                table: "ShoppingLists",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "UsesAccountLedger",
                table: "ShoppingLists",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE "ShoppingLists" SET "UsesAccountLedger" = TRUE,
                    "IsFromBalance" = ("AccountId" IS NOT NULL);
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShoppingLists_AccountLedger_Source",
                table: "ShoppingLists",
                sql: "(NOT \"UsesAccountLedger\" AND \"AccountId\" IS NULL) OR (\"UsesAccountLedger\" AND \"IsFromBalance\" = (\"AccountId\" IS NOT NULL))");
        }
    }
}
