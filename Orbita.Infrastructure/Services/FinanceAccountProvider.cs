using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Services;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Services;

/// <summary>Preserves existing team budgets; a new solo budget uses the member's personal default.</summary>
public sealed class FinanceAccountProvider(OrbitaDbContext db, IDefaultAccountProvider defaults) : IFinanceAccountProvider
{
    public async Task<Account> EnsureAsync(Guid teamId, CancellationToken ct = default)
    {
        await using var tx = await db.BeginLocalTransactionAsync(ct);
        await db.FlushBeforeSetBasedAsync(ct);
        var team = await db.Teams.FromSqlInterpolated($"SELECT * FROM \"Teams\" WHERE \"Id\" = {teamId} FOR NO KEY UPDATE")
            .AsNoTracking().FirstOrDefaultAsync(ct) ?? throw new InvalidOperationException("Team not found.");
        Account account;
        if (team.FinanceAccountId.HasValue)
        {
            var bound = await db.Accounts.AsNoTracking().SingleAsync(x => x.Id == team.FinanceAccountId, ct);
            if (bound.TeamId != teamId || bound.Scope != AccountScope.Shared || bound.OwnerUserId is not null
                || bound.CurrencyCode != "RUB" || bound.IsArchived)
                throw new InvalidOperationException("Invalid finance account binding.");
            account = bound.ToDomain();
        }
        else
        {
            var metadata = await db.FinanceBalances.AsNoTracking().FirstOrDefaultAsync(x => x.TeamId == teamId, ct);
            if (metadata?.CurrentAccountId is null && (
                await db.FinanceTransactions.AnyAsync(x => x.TeamId == teamId, ct)
                || metadata is not null && (metadata.Balance != 0 || metadata.PreviousMonthBalance != 0)))
                throw new InvalidOperationException("Existing finance data must be migrated first.");
            var members = await db.Users.Where(x => x.TeamId == teamId).OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(ct);
            if (members.Count == 0) throw new InvalidOperationException("The team has no member to create its finance account.");
            if (members.Count == 1)
                account = await defaults.EnsureAsync(members[0], teamId, ct);
            else
            {
                if (!await db.Currencies.AnyAsync(x => x.Code == "RUB", ct))
                    throw new InvalidOperationException("RUB is missing from the currency dictionary.");
                account = Account.Create(new UserId(members[0]), new TeamId(teamId), "Общий баланс", "RUB", 0m,
                    AccountScope.Shared, null);
                db.Accounts.Add(account.ToEntity());
                await db.SaveChangesAsync(ct);
                await db.Teams.Where(x => x.Id == teamId).ExecuteUpdateAsync(s => s.SetProperty(x => x.FinanceAccountId, account.Id.Id), ct);
                db.DetachTracked<TeamEntity>(x => x.Id == teamId);
            }
        }
        // Keep past sources discoverable when a default changes or a solo user forms a family.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "FinanceAccountSources" ("AccountId", "TeamId") VALUES ({account.Id.Id}, {teamId})
            ON CONFLICT ("AccountId") DO NOTHING;
            """, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "FinanceBalances" ("TeamId", "Balance", "PreviousMonthBalance", "UpdatedAt", "CurrentAccountId")
            VALUES ({teamId}, 0, 0, {DateTime.UtcNow}, {account.Id.Id})
            ON CONFLICT ("TeamId") DO UPDATE SET "CurrentAccountId" = EXCLUDED."CurrentAccountId",
                "PreviousMonthBalance" = 0, "LastMonthClosedAt" = NULL, "UpdatedAt" = EXCLUDED."UpdatedAt"
            WHERE "FinanceBalances"."CurrentAccountId" IS DISTINCT FROM EXCLUDED."CurrentAccountId";
            """, ct);
        db.DetachTracked<FinanceBalanceEntity>(x => x.TeamId == teamId);
        await tx.CommitAsync(ct);
        return account;
    }
}
