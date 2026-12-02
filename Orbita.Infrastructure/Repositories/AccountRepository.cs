using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Domain.Entities;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

public class AccountRepository(OrbitaDbContext db) : IAccountRepository
{
    public async Task<List<Account>> GetByTeamAsync(Guid teamId, CancellationToken ct = default, bool includeArchived = false)
    {
        var entities = await db.Accounts
            .AsNoTracking()
            .Where(x => x.TeamId == teamId && (includeArchived || !x.IsArchived))
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(ct);

        return entities.Select(x => x.ToDomain()).ToList();
    }

    public async Task<bool> RequiresWholeKopecksAsync(Guid id, CancellationToken ct = default)
        => await db.Users.AnyAsync(x => x.DefaultAccountId == id, ct)
            || await db.FinanceAccountSources.AnyAsync(x => x.AccountId == id, ct);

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

    public async Task<Account?> UpdateAsync(Account account, bool updateName, bool updateIncludeInTotal, bool updateArchived, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Account metadata changes require a transaction.");
        await db.FlushBeforeSetBasedAsync(ct);
        // NO KEY UPDATE serializes monetary/archival changes without blocking FK checks for new operations.
        var current = await db.Accounts.FromSqlInterpolated($"SELECT * FROM \"Accounts\" WHERE \"Id\" = {account.Id.Id} FOR NO KEY UPDATE")
            .AsNoTracking().FirstOrDefaultAsync(ct);
        if (current is null) return null;
        if (updateArchived && account.IsArchived)
        {
            if (current.Balance != 0m
                || await db.Users.AnyAsync(x => x.DefaultAccountId == account.Id.Id, ct)
                || await db.Teams.AnyAsync(x => x.FinanceAccountId == account.Id.Id, ct)
                || await db.FinanceBalances.AnyAsync(x => x.CurrentAccountId == account.Id.Id, ct)
                || await db.SavingsGoals.AnyAsync(x => x.AccountId == account.Id.Id, ct)) return null;
        }
        await db.Accounts.Where(x => x.Id == account.Id.Id).ExecuteUpdateAsync(update => update
            .SetProperty(x => x.Name, x => updateName ? account.Name : x.Name)
            .SetProperty(x => x.IncludeInTotal, x => updateIncludeInTotal ? account.IncludeInTotal : x.IncludeInTotal)
            .SetProperty(x => x.IsArchived, x => updateArchived ? account.IsArchived : x.IsArchived)
            .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), ct);
        db.DetachTracked<Orbita.Infrastructure.Entities.AccountEntity>(x => x.Id == account.Id.Id);
        return await GetAsync(account.Id.Id, ct);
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
            .Where(x => x.Id == id && !x.IsArchived && (!minimumBalance.HasValue || x.Balance + delta >= minimumBalance.Value))
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Balance, x => x.Balance + delta)
                .SetProperty(x => x.UpdatedAt, now),
                ct);

        return affected == 0 ? null : await GetAsync(id, ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Account deletion requires a transaction.");
        await db.FlushBeforeSetBasedAsync(ct);
        var account = await db.Accounts.FromSqlInterpolated($"SELECT * FROM \"Accounts\" WHERE \"Id\" = {id} FOR NO KEY UPDATE")
            .AsNoTracking().FirstOrDefaultAsync(ct);
        if (account is null) return false;
        if (await db.AccountTransactions.AnyAsync(x => x.AccountId == id, ct)
            || await db.Users.AnyAsync(x => x.DefaultAccountId == id, ct)
            || await db.Teams.AnyAsync(x => x.FinanceAccountId == id, ct)
            || await db.FinanceBalances.AnyAsync(x => x.CurrentAccountId == id, ct)
            || await db.SavingsGoals.AnyAsync(x => x.AccountId == id, ct)
            || await db.ShoppingLists.AnyAsync(x => x.AccountId == id, ct)) return false;
        try
        {
            var affected = await db.Accounts.Where(x => x.Id == id).ExecuteDeleteAsync(ct);
            db.DetachTracked<Orbita.Infrastructure.Entities.AccountEntity>(x => x.Id == id);
            return affected == 1;
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == Npgsql.PostgresErrorCodes.ForeignKeyViolation)
        {
            // The caller rolls back the transaction, including a concurrent FK conflict.
            return false;
        }
    }
}
