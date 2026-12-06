using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Domain.Entities;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

public class SavingsGoalRepository(OrbitaDbContext db) : ISavingsGoalRepository
{
    public Task<bool> IsLinkedAccountAsync(Guid accountId, CancellationToken ct = default)
        => db.SavingsGoals.AnyAsync(x => x.AccountId == accountId, ct);

    public async Task<List<SavingsGoal>> GetByTeamAsync(Guid teamId, CancellationToken ct = default)
    {
        var entities = await db.SavingsGoals
            .AsNoTracking().Include(x => x.Account)
            .Where(x => x.TeamId == teamId)
            .ToListAsync(ct);

        return entities.Select(x => x.ToDomain()).ToList();
    }

    public async Task<SavingsGoal?> GetAsync(Guid id, CancellationToken ct = default)
    {
        // AsNoTracking: суммы меняются атомарными UPDATE в обход трекера.
        var entity = await db.SavingsGoals.AsNoTracking().Include(x => x.Account).FirstOrDefaultAsync(x => x.Id == id, ct);
        return entity?.ToDomain();
    }

    public async Task<SavingsGoal?> GetForUpdateAsync(Guid id, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Locking a savings goal requires a transaction.");
        await db.FlushBeforeSetBasedAsync(ct);
        // Lock only the goal row; its optional account is loaded by the separate read below.
        var locked = await db.SavingsGoals.FromSqlInterpolated($"SELECT * FROM \"SavingsGoals\" WHERE \"Id\" = {id} FOR UPDATE")
            .AsNoTracking().FirstOrDefaultAsync(ct);
        return locked is null ? null : await GetAsync(id, ct);
    }

    public async Task<SavingsGoal> CreateAsync(SavingsGoal goal, CancellationToken ct = default)
    {
        var entity = goal.ToEntity();
        await db.SavingsGoals.AddAsync(entity, ct);
        if (entity.AccountId.HasValue)
            entity.Account = await db.Accounts.FindAsync(new object[] { entity.AccountId.Value }, ct)
                ?? throw new InvalidOperationException("Savings account not found.");
        return entity.ToDomain();
    }

    public async Task<SavingsGoal?> UpdateDetailsAsync(Guid id, string name, long target, CancellationToken ct = default)
    {
        // Условие x.Current <= target страхует от параллельного пополнения между
        // проверкой в домене и этим UPDATE.
        await db.FlushBeforeSetBasedAsync(ct);

        var affected = await db.SavingsGoals
            .Where(x => x.Id == id && (x.AccountId == null ? x.Current <= target : x.Account!.Balance <= target / 100m))
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Name, name)
                .SetProperty(x => x.Target, target),
                ct);

        return affected == 0 ? null : await GetAsync(id, ct);
    }

    public async Task<SavingsGoal?> AdjustCurrentAsync(Guid id, long delta, CancellationToken ct = default)
    {
        await db.FlushBeforeSetBasedAsync(ct);

        var affected = await db.SavingsGoals
            .Where(x => x.Id == id && x.AccountId == null && x.Current + delta >= 0)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Current, x => x.Current + delta),
                ct);

        return affected == 0 ? null : await GetAsync(id, ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Savings goal deletion requires a transaction.");
        await db.FlushBeforeSetBasedAsync(ct);
        // The caller holds the goal lock until its backing account is deleted or archived.
        var affected = await db.SavingsGoals
            .Where(x => x.Id == id && (x.AccountId == null ? x.Current == 0 : x.Account!.Balance == 0m))
            .ExecuteDeleteAsync(ct);
        if (affected > 0)
            db.DetachTracked<Orbita.Infrastructure.Entities.SavingsGoalEntity>(x => x.Id == id);
        return affected > 0;
    }
}
