using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbita.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CutOverFinanceToAccountLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "AccountTransactions",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.Sql("""
                LOCK TABLE "Teams", "Accounts", "AccountTransactions", "FinanceBalances", "FinanceTransactions", "SavingsGoals", "ShoppingLists", "ShoppingListItems" IN ACCESS EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Teams" WHERE "FinanceAccountId" IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM "SavingsGoals" WHERE "AccountId" IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM "ShoppingLists" WHERE "UsesAccountLedger" OR "AccountId" IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM "ShoppingListItems" WHERE "AccountTransactionId" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Finance cutover requires unbound legacy data; review partial/manual migrations first.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "FinanceTransactions" WHERE "Amount" = 0 OR btrim("Title") = '') THEN
                        RAISE EXCEPTION 'Review legacy operations with zero amount or empty title before cutover.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "FinanceTransactions" f JOIN "AccountTransactions" a ON a."Id" = f."Id") THEN
                        RAISE EXCEPTION 'Legacy and account transaction IDs collide; refusing to overwrite history.';
                    END IF;
                    -- Preserve empty orphan balance metadata; missing teams with funds or history still block cutover.
                    IF EXISTS (SELECT 1 FROM "FinanceTransactions" f LEFT JOIN "Teams" t ON t."Id" = f."TeamId" WHERE t."Id" IS NULL)
                        OR EXISTS (SELECT 1 FROM "FinanceBalances" b LEFT JOIN "Teams" t ON t."Id" = b."TeamId" WHERE t."Id" IS NULL AND (b."Balance" <> 0 OR b."PreviousMonthBalance" <> 0))
                        OR EXISTS (SELECT 1 FROM "SavingsGoals" g LEFT JOIN "Teams" t ON t."Id" = g."TeamId" WHERE t."Id" IS NULL)
                        OR EXISTS (SELECT 1 FROM "ShoppingLists" l LEFT JOIN "Teams" t ON t."Id" = l."TeamId" WHERE t."Id" IS NULL) THEN
                        RAISE EXCEPTION 'Legacy financial data references a missing team.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "FinanceTransactions" f JOIN "FinanceCategories" c ON c."Id" = f."CategoryId" WHERE c."TeamId" <> f."TeamId") THEN
                        RAISE EXCEPTION 'A legacy operation references another team category.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "SavingsGoals" WHERE "Current" < 0) THEN
                        RAISE EXCEPTION 'Review negative legacy savings before cutover.';
                    END IF;
                    -- A list records the planned source; its existing payments keep their actual source.
                    IF EXISTS (SELECT 1 FROM "ShoppingListItems" i
                        JOIN "ShoppingLists" l ON l."Id" = i."ListId"
                        JOIN "FinanceTransactions" f ON f."Id" = i."FinanceTransactionId"
                        WHERE f."TeamId" <> l."TeamId"
                            OR NOT i."Bought" OR i."Price" IS NULL OR i."Price" <= 0 OR f."Amount" <> -i."Price") THEN
                        RAISE EXCEPTION 'Review a linked shopping payment: team, price or bought status is inconsistent.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "FinanceTransactions" f WHERE f."IsFromBalance"
                        AND NOT EXISTS (SELECT 1 FROM "FinanceBalances" b WHERE b."TeamId" = f."TeamId")) THEN
                        RAISE EXCEPTION 'A shared legacy operation has no known balance; reconcile the team first.';
                    END IF;
                END $$;
                
                INSERT INTO "Currencies" ("Code", "Name", "NumCode", "Kind", "RateToRub", "Nominal", "RateFetchedAt")
                VALUES ('RUB', 'Российский рубль', 643, 0, 1, 1, NULL)
                ON CONFLICT ("Code") DO UPDATE SET "RateToRub" = 1, "Nominal" = 1;
                
                CREATE TEMP TABLE "_OrbitaFinanceTeams" ON COMMIT DROP AS
                SELECT t."Id" AS "TeamId", md5('orbita:finance:' || t."Id"::text)::uuid AS "AccountId",
                    COALESCE(
                        (SELECT u."Id" FROM "AspNetUsers" u WHERE u."TeamId" = t."Id" ORDER BY u."Id" LIMIT 1),
                        (SELECT f."CreatorId" FROM "FinanceTransactions" f WHERE f."TeamId" = t."Id" ORDER BY f."Id" LIMIT 1),
                        (SELECT g."CreatorId" FROM "SavingsGoals" g WHERE g."TeamId" = t."Id" ORDER BY g."Id" LIMIT 1),
                        (SELECT l."CreatorId" FROM "ShoppingLists" l WHERE l."TeamId" = t."Id" ORDER BY l."Id" LIMIT 1)
                    ) AS "CreatorId", COALESCE(b."Balance", 0)::numeric / 100 AS "Balance"
                FROM "Teams" t LEFT JOIN "FinanceBalances" b ON b."TeamId" = t."Id";
                CREATE TEMP TABLE "_OrbitaSavingsAccounts" ON COMMIT DROP AS
                SELECT g."Id" AS "GoalId", md5('orbita:savings:' || g."Id"::text)::uuid AS "AccountId",
                    g."TeamId", g."CreatorId", g."Current"::numeric / 100 AS "Balance", left('Накопления: ' || g."Name", 100) AS "Name"
                FROM "SavingsGoals" g;
                CREATE TEMP TABLE "_OrbitaShoppingLinks" ON COMMIT DROP AS
                SELECT "Id", "FinanceTransactionId" FROM "ShoppingListItems" WHERE "FinanceTransactionId" IS NOT NULL;
                
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "_OrbitaFinanceTeams" m WHERE m."CreatorId" IS NULL AND (
                        EXISTS (SELECT 1 FROM "FinanceBalances" b WHERE b."TeamId" = m."TeamId" AND (b."Balance" <> 0 OR b."PreviousMonthBalance" <> 0))
                        OR EXISTS (SELECT 1 FROM "FinanceTransactions" f WHERE f."TeamId" = m."TeamId")
                        OR EXISTS (SELECT 1 FROM "SavingsGoals" g WHERE g."TeamId" = m."TeamId")
                        OR EXISTS (SELECT 1 FROM "ShoppingLists" l WHERE l."TeamId" = m."TeamId"))) THEN
                        RAISE EXCEPTION 'A team with financial history has no recoverable account creator.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "Accounts" a JOIN (
                        SELECT "AccountId" FROM "_OrbitaFinanceTeams" WHERE "CreatorId" IS NOT NULL
                        UNION ALL SELECT "AccountId" FROM "_OrbitaSavingsAccounts") m ON m."AccountId" = a."Id") THEN
                        RAISE EXCEPTION 'A generated migration account ID already exists.';
                    END IF;
                    IF EXISTS (SELECT "AccountId" FROM (
                        SELECT "AccountId" FROM "_OrbitaFinanceTeams" WHERE "CreatorId" IS NOT NULL
                        UNION ALL SELECT "AccountId" FROM "_OrbitaSavingsAccounts") m GROUP BY "AccountId" HAVING count(*) > 1) THEN
                        RAISE EXCEPTION 'Generated migration account IDs collide.';
                    END IF;
                END $$;
                
                INSERT INTO "Accounts" ("Id", "CreatorId", "TeamId", "Name", "CurrencyCode", "Balance", "OpeningBalance", "Scope", "OwnerUserId", "CreatedAt", "UpdatedAt")
                SELECT "AccountId", "CreatorId", "TeamId", 'Общий баланс', 'RUB', "Balance", "Balance", 2, NULL, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
                FROM "_OrbitaFinanceTeams" WHERE "CreatorId" IS NOT NULL;
                INSERT INTO "Accounts" ("Id", "CreatorId", "TeamId", "Name", "CurrencyCode", "Balance", "OpeningBalance", "Scope", "OwnerUserId", "CreatedAt", "UpdatedAt")
                SELECT "AccountId", "CreatorId", "TeamId", "Name", 'RUB', "Balance", "Balance", 2, NULL, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
                FROM "_OrbitaSavingsAccounts";
                INSERT INTO "AccountTransactions" ("Id", "AccountId", "CreatorId", "TeamId", "CategoryId", "Title", "Amount", "Kind", "TransferGroupId", "CurrencyCode", "AmountRub", "RateToRub", "RateAt", "IsRateApproximate", "OccurredOn", "CreatedAt", "UpdatedAt")
                SELECT f."Id", CASE WHEN f."IsFromBalance" THEN m."AccountId" ELSE NULL END,
                    f."CreatorId", f."TeamId", f."CategoryId", f."Title", f."Amount"::numeric / 100,
                    CASE WHEN f."Amount" < 0 THEN 1 ELSE 2 END, NULL, 'RUB', f."Amount"::numeric / 100, 1, NULL, FALSE,
                    (f."CreatedAt" AT TIME ZONE 'UTC')::date, f."CreatedAt", f."CreatedAt"
                FROM "FinanceTransactions" f JOIN "_OrbitaFinanceTeams" m ON m."TeamId" = f."TeamId" AND m."CreatorId" IS NOT NULL;
                UPDATE "Accounts" a SET "OpeningBalance" = a."Balance" - COALESCE(
                    (SELECT sum(x."Amount") FROM "AccountTransactions" x WHERE x."AccountId" = a."Id"), 0)
                FROM "_OrbitaFinanceTeams" m WHERE a."Id" = m."AccountId" AND m."CreatorId" IS NOT NULL;
                UPDATE "SavingsGoals" g SET "AccountId" = m."AccountId" FROM "_OrbitaSavingsAccounts" m WHERE g."Id" = m."GoalId";
                UPDATE "ShoppingListItems" SET "AccountTransactionId" = "FinanceTransactionId", "FinanceTransactionId" = NULL
                WHERE "FinanceTransactionId" IS NOT NULL;
                UPDATE "ShoppingLists" l SET "UsesAccountLedger" = TRUE,
                    "AccountId" = CASE WHEN l."IsFromBalance" THEN m."AccountId" ELSE NULL END
                FROM "_OrbitaFinanceTeams" m WHERE m."TeamId" = l."TeamId" AND m."CreatorId" IS NOT NULL;
                INSERT INTO "FinanceBalances" ("TeamId", "Balance", "PreviousMonthBalance", "LastMonthClosedAt", "UpdatedAt")
                SELECT "TeamId", 0, 0, NULL, CURRENT_TIMESTAMP FROM "_OrbitaFinanceTeams" WHERE "CreatorId" IS NOT NULL
                ON CONFLICT ("TeamId") DO NOTHING;
                UPDATE "Teams" t SET "FinanceAccountId" = m."AccountId" FROM "_OrbitaFinanceTeams" m
                WHERE t."Id" = m."TeamId" AND m."CreatorId" IS NOT NULL;
                
                DO $$
                BEGIN
                    IF (SELECT count(*) FROM "FinanceTransactions") <> (
                        SELECT count(*) FROM "AccountTransactions" a JOIN "FinanceTransactions" f ON f."Id" = a."Id") THEN
                        RAISE EXCEPTION 'Transaction count reconciliation failed.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "AccountTransactions" a
                        JOIN "FinanceTransactions" f ON f."Id" = a."Id"
                        JOIN "_OrbitaFinanceTeams" m ON m."TeamId" = f."TeamId"
                        WHERE a."AccountId" IS DISTINCT FROM CASE WHEN f."IsFromBalance" THEN m."AccountId" ELSE NULL END) THEN
                        RAISE EXCEPTION 'A migrated payment source differs from its original transaction.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "_OrbitaFinanceTeams" m JOIN "Accounts" a ON a."Id" = m."AccountId"
                        WHERE a."Balance" <> m."Balance" OR a."OpeningBalance" + COALESCE(
                            (SELECT sum(x."Amount") FROM "AccountTransactions" x WHERE x."AccountId" = a."Id"), 0) <> a."Balance") THEN
                        RAISE EXCEPTION 'Finance balance reconciliation failed.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "_OrbitaSavingsAccounts" m JOIN "SavingsGoals" g ON g."Id" = m."GoalId"
                        JOIN "Accounts" a ON a."Id" = g."AccountId" WHERE a."Balance" <> m."Balance" OR a."OpeningBalance" <> m."Balance") THEN
                        RAISE EXCEPTION 'Savings balance reconciliation failed.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "_OrbitaShoppingLinks" m JOIN "ShoppingListItems" i ON i."Id" = m."Id"
                        WHERE i."AccountTransactionId" IS DISTINCT FROM m."FinanceTransactionId" OR i."FinanceTransactionId" IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM "ShoppingLists" WHERE NOT "UsesAccountLedger") THEN
                        RAISE EXCEPTION 'Shopping payment reconciliation failed.';
                    END IF;
                END $$;
                
                CREATE FUNCTION "OrbitaRejectArchivedFinanceWrite"() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Legacy financial storage is read-only after account-ledger cutover.';
                END $$;
                CREATE TRIGGER "TR_FinanceTransactions_ReadOnly" BEFORE INSERT OR UPDATE OR DELETE ON "FinanceTransactions"
                FOR EACH STATEMENT EXECUTE FUNCTION "OrbitaRejectArchivedFinanceWrite"();
                CREATE TRIGGER "TR_FinanceBalances_FrozenBalance" BEFORE UPDATE OF "Balance" ON "FinanceBalances"
                FOR EACH STATEMENT EXECUTE FUNCTION "OrbitaRejectArchivedFinanceWrite"();
                CREATE TRIGGER "TR_SavingsGoals_FrozenCurrent" BEFORE UPDATE OF "Current" ON "SavingsGoals"
                FOR EACH ROW WHEN (OLD."AccountId" IS NOT NULL AND NEW."Current" IS DISTINCT FROM OLD."Current")
                EXECUTE FUNCTION "OrbitaRejectArchivedFinanceWrite"();
                CREATE TRIGGER "TR_SavingsGoals_PreserveLinked" BEFORE DELETE ON "SavingsGoals"
                FOR EACH ROW WHEN (OLD."AccountId" IS NOT NULL) EXECUTE FUNCTION "OrbitaRejectArchivedFinanceWrite"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Finance cutover is irreversible. Restore a consistent pre-cutover database backup instead.");
        }
    }
}
