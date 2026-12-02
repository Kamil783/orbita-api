using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Helpers;
using Orbita.Domain.Entities;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

/// <summary>Balance is read from Accounts; FinanceBalances retains only month-close metadata.</summary>
public class FinanceBalanceRepository(OrbitaDbContext db, IFinanceAccountProvider financeAccounts) : IFinanceBalanceRepository
{
    private IQueryable<BalanceRow> Rows() =>
        from b in db.FinanceBalances.AsNoTracking()
        join t in db.Teams on b.TeamId equals t.Id
        join a in db.Accounts on t.FinanceAccountId equals (Guid?)a.Id
        select new BalanceRow { TeamId = b.TeamId, Balance = a.Balance, Previous = b.PreviousMonthBalance,
            ClosedAt = b.LastMonthClosedAt, UpdatedAt = a.UpdatedAt };

    public async Task<FinanceBalance?> GetAsync(Guid teamId, CancellationToken ct = default)
    {
        var row = await Rows().FirstOrDefaultAsync(x => x.TeamId == teamId, ct);
        return row is null ? null : Map(row);
    }
    public async Task<List<FinanceBalance>> GetAllAsync(CancellationToken ct = default)
        => (await Rows().ToListAsync(ct)).Select(Map).ToList();
    public async Task<FinanceBalance> EnsureAsync(Guid teamId, CancellationToken ct = default)
    {
        await financeAccounts.EnsureAsync(teamId, ct);
        return await GetAsync(teamId, ct) ?? throw new InvalidOperationException("Month-close metadata not found.");
    }
    public Task<FinanceBalance> CreateAsync(FinanceBalance balance, CancellationToken ct = default)
        => throw new NotSupportedException("Finance account provisioning owns balance initialization.");
    public Task<FinanceBalance?> AdjustAsync(Guid teamId, long delta, CancellationToken ct = default)
        => throw new NotSupportedException("Record an account transaction or adjustment instead.");

    public async Task<bool> CloseMonthAsync(Guid teamId, DateTime currentMonthStart, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        await db.FlushBeforeSetBasedAsync(ct);
        var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "FinanceBalances" AS b
            SET "PreviousMonthBalance" = (a."Balance" * 100)::bigint,
                "LastMonthClosedAt" = {currentMonthStart}, "UpdatedAt" = {now}
            FROM "Teams" AS t JOIN "Accounts" AS a ON a."Id" = t."FinanceAccountId"
            WHERE b."TeamId" = {teamId} AND t."Id" = b."TeamId"
                AND (b."LastMonthClosedAt" IS NULL OR b."LastMonthClosedAt" < {currentMonthStart});
            """, ct);
        return affected > 0;
    }
    private static FinanceBalance Map(BalanceRow row) => FinanceBalance.Restore(new(row.TeamId),
        LegacyFinanceProjection.ToKopecks(row.Balance), row.Previous, row.ClosedAt, row.UpdatedAt);
    private sealed class BalanceRow
    {
        public Guid TeamId { get; set; }
        public decimal Balance { get; set; }
        public long Previous { get; set; }
        public DateTime? ClosedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
