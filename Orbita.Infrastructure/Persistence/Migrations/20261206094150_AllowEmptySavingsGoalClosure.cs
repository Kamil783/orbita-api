using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowEmptySavingsGoalClosure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "TR_SavingsGoals_PreserveLinked" ON "SavingsGoals";
                CREATE FUNCTION "OrbitaGuardSavingsGoalClosure"() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE current_balance numeric;
                BEGIN
                    IF OLD."AccountId" IS NOT NULL THEN
                        SELECT "Balance" INTO current_balance FROM "Accounts"
                        WHERE "Id" = OLD."AccountId" AND "TeamId" = OLD."TeamId" FOR NO KEY UPDATE;
                        IF NOT FOUND OR current_balance <> 0 THEN
                            RAISE EXCEPTION 'Withdraw all saved funds before closing the goal.';
                        END IF;
                    ELSIF OLD."Current" <> 0 THEN
                        RAISE EXCEPTION 'Withdraw all saved funds before closing the goal.';
                    END IF;
                    RETURN OLD;
                END $$;
                CREATE TRIGGER "TR_SavingsGoals_PreserveLinked" BEFORE DELETE ON "SavingsGoals"
                FOR EACH ROW EXECUTE FUNCTION "OrbitaGuardSavingsGoalClosure"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "TR_SavingsGoals_PreserveLinked" ON "SavingsGoals";
                DROP FUNCTION "OrbitaGuardSavingsGoalClosure"();
                CREATE TRIGGER "TR_SavingsGoals_PreserveLinked" BEFORE DELETE ON "SavingsGoals"
                FOR EACH ROW WHEN (OLD."AccountId" IS NOT NULL)
                EXECUTE FUNCTION "OrbitaRejectArchivedFinanceWrite"();
                """);
        }
    }
}
