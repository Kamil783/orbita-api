using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Services;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Services;

public sealed class FinanceAccountProvider(OrbitaDbContext db) : IFinanceAccountProvider
{
    public async Task<Account> EnsureAsync(Guid teamId, CancellationToken ct = default)
    {
        var team = await db.Teams.AsNoTracking().FirstOrDefaultAsync(x => x.Id == teamId, ct)
            ?? throw new InvalidOperationException("Team not found.");
        if (team.FinanceAccountId.HasValue)
            return await ReadBoundAsync(teamId, team.FinanceAccountId.Value, ct);

        // Serialize first creation so concurrent requests cannot create two finance accounts.
        await using var tx = await db.BeginLocalTransactionAsync(ct);
        await db.FlushBeforeSetBasedAsync(ct);
        team = await db.Teams.FromSqlInterpolated($"SELECT * FROM \"Teams\" WHERE \"Id\" = {teamId} FOR UPDATE")
            .AsNoTracking().SingleAsync(ct);
        if (team.FinanceAccountId.HasValue)
        {
            var existing = await ReadBoundAsync(teamId, team.FinanceAccountId.Value, ct);
            await tx.CommitAsync(ct);
            return existing;
        }
        var metadata = await db.FinanceBalances.FirstOrDefaultAsync(x => x.TeamId == teamId, ct);
        if (await db.FinanceTransactions.AnyAsync(x => x.TeamId == teamId, ct)
            || await db.SavingsGoals.AnyAsync(x => x.TeamId == teamId, ct)
            || await db.ShoppingLists.AnyAsync(x => x.TeamId == teamId, ct)
            || metadata is not null && (metadata.Balance != 0 || metadata.PreviousMonthBalance != 0))
            throw new InvalidOperationException("Existing finance data must be migrated before creating the finance account.");
        var creatorId = await db.Users.Where(x => x.TeamId == teamId).OrderBy(x => x.Id)
            .Select(x => (Guid?)x.Id).FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("The team has no member to create its finance account.");
        if (!await db.Currencies.AnyAsync(x => x.Code == "RUB", ct))
            throw new InvalidOperationException("RUB is missing from the currency dictionary.");
        var account = Account.Create(new UserId(creatorId), new TeamId(teamId), "Общий баланс", "RUB", 0m,
            AccountScope.Shared, null);
        db.Accounts.Add(account.ToEntity());
        if (metadata is null)
            db.FinanceBalances.Add(new FinanceBalanceEntity { TeamId = teamId, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        await db.Teams.Where(x => x.Id == teamId).ExecuteUpdateAsync(
            s => s.SetProperty(x => x.FinanceAccountId, account.Id.Id), ct);
        await tx.CommitAsync(ct);
        return account;
    }

    private async Task<Account> ReadBoundAsync(Guid teamId, Guid accountId, CancellationToken ct)
    {
        var entity = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == accountId, ct)
            ?? throw new InvalidOperationException("Finance account not found.");
        if (entity.TeamId != teamId || entity.Scope != AccountScope.Shared || entity.CurrencyCode != "RUB" || entity.OwnerUserId is not null)
            throw new InvalidOperationException("Invalid finance account binding.");
        return entity.ToDomain();
    }
}
