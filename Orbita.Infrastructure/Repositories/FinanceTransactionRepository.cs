using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Helpers;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

/// <summary>Read-only compatibility projection. All writes use AccountService.</summary>
public class FinanceTransactionRepository(OrbitaDbContext db) : IFinanceTransactionRepository
{
    private IQueryable<AccountTransactionEntity> Compatible() => db.AccountTransactions.AsNoTracking()
        .Where(x => x.CurrencyCode == "RUB" && x.Amount % 0.01m == 0
            && (x.Kind == AccountTransactionKind.Expense || x.Kind == AccountTransactionKind.Income)
            && (x.AccountId == null || db.FinanceAccountSources.Any(s => s.TeamId == x.TeamId && s.AccountId == x.AccountId)));

    public async Task<List<FinanceTransaction>> GetForUserAsync(Guid teamId, Guid creatorId, CancellationToken ct = default)
        => (await Compatible().Where(x => x.TeamId == teamId).OrderByDescending(x => x.OccurredOn)
            .ThenByDescending(x => x.CreatedAt).ToListAsync(ct)).Select(x => LegacyFinanceProjection.ToLegacy(x.ToDomain())).ToList();

    public async Task<FinanceTransaction?> GetAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await Compatible().FirstOrDefaultAsync(x => x.Id == id, ct);
        return entity is null ? null : LegacyFinanceProjection.ToLegacy(entity.ToDomain());
    }

    public async Task<List<FinanceTransaction>> GetByTeamInPeriodAsync(Guid teamId, DateTime from, DateTime to, CancellationToken ct = default)
    {
        var start = DateOnly.FromDateTime(from);
        var end = DateOnly.FromDateTime(to);
        return (await Compatible().Where(x => x.TeamId == teamId && x.OccurredOn >= start && x.OccurredOn < end)
            .OrderBy(x => x.OccurredOn).ToListAsync(ct)).Select(x => LegacyFinanceProjection.ToLegacy(x.ToDomain())).ToList();
    }

    public Task<FinanceTransaction> CreateAsync(FinanceTransaction transaction, CancellationToken ct = default)
        => throw new NotSupportedException("Use the account transaction service.");
    public Task<FinanceTransaction?> UpdateAsync(FinanceTransaction transaction, CancellationToken ct = default)
        => throw new NotSupportedException("Use the account transaction service.");
    public Task DeleteAsync(Guid id, CancellationToken ct = default)
        => throw new NotSupportedException("Use the account transaction service.");
}
