using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Helpers;
using Orbita.Domain.Entities;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

/// <summary>Read-only budget-account balance. Monthly capital observations are stored separately for all accounts.</summary>
public class FinanceBalanceRepository(OrbitaDbContext db, IFinanceAccountProvider financeAccounts) : IFinanceBalanceRepository
{
    private IQueryable<BalanceRow> Rows() =>
        from b in db.FinanceBalances.AsNoTracking()
        join a in db.Accounts on b.CurrentAccountId equals (Guid?)a.Id
        select new BalanceRow { TeamId = b.TeamId, Balance = a.Balance, UpdatedAt = a.UpdatedAt };

    public async Task<FinanceBalance?> GetAsync(Guid teamId, CancellationToken ct = default)
    {
        var row = await Rows().FirstOrDefaultAsync(x => x.TeamId == teamId, ct);
        return row is null ? null : Map(row);
    }
    public async Task<FinanceBalance> EnsureAsync(Guid teamId, CancellationToken ct = default)
    {
        await financeAccounts.EnsureAsync(teamId, ct);
        return await GetAsync(teamId, ct) ?? throw new InvalidOperationException("Finance account binding not found.");
    }
    private static FinanceBalance Map(BalanceRow row) => FinanceBalance.Restore(new(row.TeamId),
        BudgetMoney.ToKopecks(row.Balance), row.UpdatedAt);
    private sealed class BalanceRow
    {
        public Guid TeamId { get; set; }
        public decimal Balance { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
