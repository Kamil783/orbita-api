using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Domain.Entities;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

public class SavingsGoalRepository(OrbitaDbContext db) : ISavingsGoalRepository
{
    public async Task<List<SavingsGoal>> GetByTeamAsync(Guid teamId, CancellationToken ct = default)
    {
        var entities = await db.SavingsGoals
            .AsNoTracking()
            .Where(x => x.TeamId == teamId)
            .ToListAsync(ct);

        return entities.Select(x => x.ToDomain()).ToList();
    }

    public async Task<SavingsGoal?> GetAsync(Guid id, CancellationToken ct = default)
    {
        // AsNoTracking: суммы меняются атомарными UPDATE в обход трекера.
        var entity = await db.SavingsGoals.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return entity?.ToDomain();
    }

    public async Task<SavingsGoal> CreateAsync(SavingsGoal goal, CancellationToken ct = default)
    {
        var entity = goal.ToEntity();
        await db.SavingsGoals.AddAsync(entity, ct);
        return entity.ToDomain();
    }

    public async Task<SavingsGoal?> UpdateDetailsAsync(
        Guid id, string name, long target, CancellationToken ct = default)
    {
        // Условие x.Current <= target страхует от параллельного пополнения между
        // проверкой в домене и этим UPDATE.
        await db.FlushBeforeSetBasedAsync(ct);

        var affected = await db.SavingsGoals
            .Where(x => x.Id == id && x.Current <= target)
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
            .Where(x => x.Id == id && x.Current + delta >= 0)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Current, x => x.Current + delta),
                ct);

        return affected == 0 ? null : await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await db.SavingsGoals.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is not null)
        {
            db.SavingsGoals.Remove(entity);
        }
    }
}
