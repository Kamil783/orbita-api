using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Domain.Entities;
using Orbita.Domain.ValueObjects;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

public class FinanceBalanceRepository(OrbitaDbContext db) : IFinanceBalanceRepository
{
    public async Task<FinanceBalance?> GetAsync(Guid teamId, CancellationToken ct = default)
    {
        // AsNoTracking: атомарные UPDATE (AdjustAsync) обходят трекер, поэтому отслеживаемая
        // копия может оказаться устаревшей — читаем всегда свежие значения из БД.
        var entity = await db.FinanceBalances
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TeamId == teamId, ct);

        return entity?.ToDomain();
    }

    public async Task<List<FinanceBalance>> GetAllAsync(CancellationToken ct = default)
    {
        var entities = await db.FinanceBalances.AsNoTracking().ToListAsync(ct);
        return entities.Select(e => e.ToDomain()).ToList();
    }

    public async Task<FinanceBalance> CreateAsync(FinanceBalance balance, CancellationToken ct = default)
    {
        var entity = balance.ToEntity();
        await db.FinanceBalances.AddAsync(entity, ct);
        await db.SaveChangesAsync(ct);
        return entity.ToDomain();
    }

    public async Task<FinanceBalance> EnsureAsync(Guid teamId, CancellationToken ct = default)
    {
        var existing = await GetAsync(teamId, ct);
        if (existing is not null)
            return existing;

        try
        {
            return await CreateAsync(FinanceBalance.Create(new TeamId(teamId)), ct);
        }
        catch (DbUpdateException)
        {
            // Гонка на первой операции команды: строку успел создать параллельный запрос.
            db.ChangeTracker.Clear();

            return await GetAsync(teamId, ct)
                   ?? throw new InvalidOperationException(
                       $"Finance balance for team {teamId} could not be created.");
        }
    }

    public async Task<FinanceBalance?> AdjustAsync(Guid teamId, long delta, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        var affected = await db.FinanceBalances
            .Where(x => x.TeamId == teamId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Balance, x => x.Balance + delta)
                .SetProperty(x => x.UpdatedAt, now),
                ct);

        return affected == 0 ? null : await GetAsync(teamId, ct);
    }

    public async Task<bool> CloseMonthAsync(Guid teamId, DateTime currentMonthStart, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        // Balance намеренно не трогаем, а перенос делаем одним UPDATE — так параллельная
        // денежная операция не может быть затёрта записью абсолютного значения.
        var affected = await db.FinanceBalances
            .Where(x => x.TeamId == teamId
                        && (x.LastMonthClosedAt == null || x.LastMonthClosedAt < currentMonthStart))
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.PreviousMonthBalance, x => x.Balance)
                .SetProperty(x => x.LastMonthClosedAt, now)
                .SetProperty(x => x.UpdatedAt, now),
                ct);

        return affected > 0;
    }
}
