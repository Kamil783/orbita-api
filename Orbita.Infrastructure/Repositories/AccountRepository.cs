using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Domain.Entities;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

public class AccountRepository(OrbitaDbContext db) : IAccountRepository
{
    public async Task<List<Account>> GetByTeamAsync(Guid teamId, CancellationToken ct = default)
    {
        var entities = await db.Accounts
            .AsNoTracking()
            .Where(x => x.TeamId == teamId)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(ct);

        return entities.Select(x => x.ToDomain()).ToList();
    }

    public async Task<Account?> GetAsync(Guid id, CancellationToken ct = default)
    {
        // AsNoTracking: баланс меняется атомарными UPDATE в обход трекера.
        var entity = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return entity?.ToDomain();
    }

    public async Task<Account> CreateAsync(Account account, CancellationToken ct = default)
    {
        var entity = account.ToEntity();
        await db.Accounts.AddAsync(entity, ct);
        return entity.ToDomain();
    }

    public async Task<Account> UpdateAsync(Account account, CancellationToken ct = default)
    {
        var entity = await db.Accounts.FirstOrDefaultAsync(x => x.Id == account.Id.Id, ct);
        if (entity is null)
            throw new InvalidOperationException("Account not found.");

        entity.Name = account.Name;
        entity.CurrencyCode = account.CurrencyCode;
        entity.UpdatedAt = account.UpdatedAt;

        return entity.ToDomain();
    }

    public Task<Account?> AdjustBalanceAsync(Guid id, decimal delta, CancellationToken ct = default)
        => AdjustBalanceCoreAsync(id, delta, null, ct);

    public Task<Account?> AdjustBalanceWithFloorAsync(Guid id, decimal delta, decimal minimumBalance, CancellationToken ct = default)
        => AdjustBalanceCoreAsync(id, delta, minimumBalance, ct);

    private async Task<Account?> AdjustBalanceCoreAsync(Guid id, decimal delta, decimal? minimumBalance, CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        await db.FlushBeforeSetBasedAsync(ct);

        var affected = await db.Accounts
            .Where(x => x.Id == id && (!minimumBalance.HasValue || x.Balance + delta >= minimumBalance.Value))
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Balance, x => x.Balance + delta)
                .SetProperty(x => x.UpdatedAt, now),
                ct);

        return affected == 0 ? null : await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await db.Accounts.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is not null)
        {
            db.Accounts.Remove(entity);
        }
    }
}
