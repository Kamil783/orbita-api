using System.Data;
using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

public sealed class AccountBalanceHistoryRepository(OrbitaDbContext db) : IAccountBalanceHistoryRepository
{
    public async Task<IReadOnlyList<Guid>> GetTeamIdsAsync(CancellationToken ct = default)
        => await db.Accounts.AsNoTracking().Select(x => x.TeamId).Distinct().ToListAsync(ct);

    public async Task<bool> CaptureMonthAsync(Guid teamId, DateTime utcNow, CancellationToken ct = default)
    {
        if (utcNow.Kind != DateTimeKind.Utc) throw new ArgumentException("Snapshot time must be UTC.", nameof(utcNow));
        var period = new DateOnly(utcNow.Year, utcNow.Month, 1);
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var id = Guid.NewGuid();
        // Atomic claim: another worker waits for commit/rollback and cannot overwrite a saved month.
        var claimed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AccountBalanceSnapshots" ("Id", "TeamId", "PeriodStart", "CapturedAt", "TotalRub", "UnvaluedAccountCount")
            VALUES ({id}, {teamId}, {period}, {utcNow}, 0, 0)
            ON CONFLICT ("TeamId", "PeriodStart") DO NOTHING;
            """, ct);
        if (claimed == 0)
        {
            if (tx is not null) await tx.CommitAsync(ct);
            return false;
        }
        try
        {
            var values = await ReadAccountsAsync(teamId, ct);
            var rows = values.Select(x => new AccountBalanceSnapshotItemEntity
            {
                SnapshotId = id, AccountId = x.Account.Id.Id, Name = x.Account.Name,
                CurrencyCode = x.Account.CurrencyCode, Balance = x.Account.Balance,
                RateToRub = x.Account.CurrencyCode == "RUB" ? 1m : x.Currency?.RateToRub,
                Nominal = x.Account.CurrencyCode == "RUB" ? 1 : x.Currency?.Nominal ?? 1,
                RateAt = x.Account.CurrencyCode == "RUB" ? null : x.Currency?.RateFetchedAt,
                BalanceRub = x.ConvertedRub, IncludeInTotal = x.Account.IncludeInTotal, IsArchived = x.Account.IsArchived,
            }).ToList();
            var included = rows.Where(x => x.IncludeInTotal && !x.IsArchived).ToList();
            db.AccountBalanceSnapshotItems.AddRange(rows);
            await db.SaveChangesAsync(ct);
            var total = included.Sum(x => x.BalanceRub ?? 0);
            var missing = included.Count(x => x.BalanceRub is null);
            await db.AccountBalanceSnapshots.Where(x => x.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.TotalRub, total).SetProperty(x => x.UnvaluedAccountCount, missing), ct);
            if (tx is not null) await tx.CommitAsync(ct);
            return true;
        }
        finally
        {
            foreach (var entry in db.ChangeTracker.Entries<AccountBalanceSnapshotItemEntity>()
                .Where(x => x.Entity.SnapshotId == id).ToArray())
                entry.State = EntityState.Detached;
        }
    }

    public async Task<AccountsTotal> GetTotalAsync(Guid teamId, DateTime utcNow, CancellationToken ct = default)
    {
        // The number displayed by the UI and its reference are read from one consistent DB view.
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var items = await ReadAccountsAsync(teamId, ct);
        var included = items.Where(x => x.Account.IncludeInTotal && !x.Account.IsArchived).ToList();
        var total = included.Sum(x => x.ConvertedRub ?? 0);
        var period = new DateOnly(utcNow.Year, utcNow.Month, 1);
        var entity = await db.AccountBalanceSnapshots.AsNoTracking().Include(x => x.Items)
            .SingleOrDefaultAsync(x => x.TeamId == teamId && x.PeriodStart == period, ct);
        var trend = BalanceTrend.Calculate(period, total, included.Select(x => x.Account.Id.Id).ToList(),
            included.Count(x => x.ConvertedRub is null), entity is null ? null : Map(entity));
        if (tx is not null) await tx.CommitAsync(ct);
        return new AccountsTotal(total, items, trend);
    }

    public async Task<IReadOnlyList<BalanceSnapshot>> GetHistoryAsync(Guid teamId, int take, CancellationToken ct = default)
        => (await db.AccountBalanceSnapshots.AsNoTracking().Where(x => x.TeamId == teamId)
            .OrderByDescending(x => x.PeriodStart).Take(take).Include(x => x.Items).ToListAsync(ct)).Select(Map).ToList();

    private async Task<List<AccountTotalItem>> ReadAccountsAsync(Guid teamId, CancellationToken ct)
    {
        // One SQL statement observes both balances and their currency quotes together.
        var accounts = await db.Accounts.AsNoTracking().Include(x => x.Currency).Where(x => x.TeamId == teamId)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToListAsync(ct);
        return accounts.Select(x =>
        {
            var currency = x.Currency?.ToDomain();
            return new AccountTotalItem(x.ToDomain(), currency?.ConvertToRub(x.Balance), currency);
        }).ToList();
    }

    private static BalanceSnapshot Map(AccountBalanceSnapshotEntity x) => new(x.Id, x.PeriodStart, x.CapturedAt,
        x.TotalRub, x.UnvaluedAccountCount, x.Items.OrderBy(i => i.AccountId).Select(i => new BalanceSnapshotItem(
            i.AccountId, i.Name, i.CurrencyCode, i.Balance, i.RateToRub, i.Nominal, i.RateAt, i.BalanceRub,
            i.IncludeInTotal, i.IsArchived)).ToList());
}
