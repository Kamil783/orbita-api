using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Services;

public sealed class DefaultAccountProvider(OrbitaDbContext db) : IDefaultAccountProvider
{
    public async Task<Account> EnsureAsync(Guid userId, Guid teamId, CancellationToken ct = default)
    {
        var existing = await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId, ct);
        if (existing.TeamId != teamId) throw new InvalidOperationException("The user's team has changed. Reload the page.");
        if (existing.DefaultAccountId.HasValue) return await ReadAsync(existing.DefaultAccountId.Value, userId, teamId, ct);
        await using var tx = await db.BeginLocalTransactionAsync(ct);
        await db.FlushBeforeSetBasedAsync(ct);
        var user = await db.Users.FromSqlInterpolated($"SELECT * FROM \"AspNetUsers\" WHERE \"Id\" = {userId} FOR NO KEY UPDATE")
            .AsNoTracking().SingleAsync(ct);
        if (user.TeamId != teamId) throw new InvalidOperationException("The user's team has changed. Reload the page.");
        if (user.DefaultAccountId.HasValue)
        {
            var account = await ReadAsync(user.DefaultAccountId.Value, userId, teamId, ct);
            await tx.CommitAsync(ct);
            return account;
        }
        var candidate = await db.Accounts.FromSqlInterpolated($"""
            SELECT a.* FROM "Accounts" a WHERE a."TeamId" = {teamId} AND a."OwnerUserId" = {userId}
              AND a."Scope" = 1 AND a."CurrencyCode" = 'RUB' AND NOT a."IsArchived"
              AND a."Balance" % 0.01 = 0
              AND NOT EXISTS (SELECT 1 FROM "SavingsGoals" g WHERE g."AccountId" = a."Id")
              AND NOT EXISTS (SELECT 1 FROM "AccountTransactions" t WHERE t."AccountId" = a."Id" AND t."Amount" % 0.01 <> 0)
            ORDER BY a."CreatedAt", a."Id" LIMIT 1 FOR NO KEY UPDATE
            """).AsNoTracking().FirstOrDefaultAsync(ct);
        Account chosen;
        if (candidate is null)
        {
            if (!await db.Currencies.AnyAsync(x => x.Code == "RUB", ct))
                throw new InvalidOperationException("RUB is missing from the currency dictionary.");
            chosen = Account.Create(new UserId(userId), new TeamId(teamId), "Основной", "RUB", 0m,
                AccountScope.Personal, new UserId(userId));
            db.Accounts.Add(chosen.ToEntity());
            await db.SaveChangesAsync(ct);
        }
        else chosen = candidate.ToDomain();
        await db.Users.Where(x => x.Id == userId).ExecuteUpdateAsync(s => s.SetProperty(x => x.DefaultAccountId, chosen.Id.Id), ct);
        db.DetachTracked<UserEntity>(x => x.Id == userId);
        await tx.CommitAsync(ct);
        return chosen;
    }

    private async Task<Account> ReadAsync(Guid accountId, Guid userId, Guid teamId, CancellationToken ct)
    {
        var account = await db.Accounts.AsNoTracking().SingleAsync(x => x.Id == accountId, ct);
        if (account.TeamId != teamId || account.IsArchived || account.CurrencyCode != "RUB"
            || account.Scope == AccountScope.Personal && account.OwnerUserId != userId)
            throw new InvalidOperationException("The default account binding is invalid.");
        return account.ToDomain();
    }

    public async Task<Result<Account>> SetAsync(Guid userId, Guid teamId, Guid accountId, CancellationToken ct = default)
    {
        await using var tx = await db.BeginLocalTransactionAsync(ct);
        await db.FlushBeforeSetBasedAsync(ct);
        var user = await db.Users.FromSqlInterpolated($"SELECT * FROM \"AspNetUsers\" WHERE \"Id\" = {userId} FOR NO KEY UPDATE")
            .AsNoTracking().SingleAsync(ct);
        if (user.TeamId != teamId) return Result<Account>.Conflict("The user's team has changed. Reload the page.");
        var account = await db.Accounts.FromSqlInterpolated($"SELECT * FROM \"Accounts\" WHERE \"Id\" = {accountId} FOR NO KEY UPDATE")
            .AsNoTracking().FirstOrDefaultAsync(ct);
        if (account is null) return Result<Account>.NotFound("Account not found.");
        if (account.TeamId != teamId || account.Scope == AccountScope.Personal && account.OwnerUserId != userId)
            return Result<Account>.Forbidden("Only an accessible shared account or your own personal account can be the default.");
        if (account.IsArchived) return Result<Account>.Conflict("An archived account cannot be the default.");
        if (account.CurrencyCode != "RUB" || account.Balance % 0.01m != 0m
            || await db.AccountTransactions.AnyAsync(x => x.AccountId == accountId && x.Amount % 0.01m != 0m, ct))
            return Result<Account>.Fail("The default account must use RUB with whole kopecks.", ErrorType.Validation);
        if (await db.SavingsGoals.AnyAsync(x => x.AccountId == accountId, ct))
            return Result<Account>.Conflict("A savings goal account cannot be the default.");
        await db.Users.Where(x => x.Id == userId).ExecuteUpdateAsync(s => s.SetProperty(x => x.DefaultAccountId, accountId), ct);
        db.DetachTracked<UserEntity>(x => x.Id == userId);
        await tx.CommitAsync(ct);
        return Result<Account>.Ok(account.ToDomain());
    }
}
