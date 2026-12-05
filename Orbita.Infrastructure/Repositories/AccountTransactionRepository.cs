using Microsoft.EntityFrameworkCore;
using System.Data;
using Orbita.Application.Models;
using Orbita.Domain.Enums;
using Orbita.Infrastructure.Entities;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Domain.Entities;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

public class AccountTransactionRepository(OrbitaDbContext db) : IAccountTransactionRepository
{
    public Task<bool> HasTransactionsAsync(Guid accountId, CancellationToken ct = default) =>
        db.AccountTransactions.AnyAsync(x => x.AccountId == accountId, ct);

    public async Task<List<AccountTransaction>> GetByAccountAsync(Guid accountId, CancellationToken ct = default)
    {
        var entities = await db.AccountTransactions.AsNoTracking()
            .Where(x => x.AccountId == accountId)
            .OrderByDescending(x => x.OccurredOn)
            .ThenByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        return entities.Select(x => x.ToDomain()).ToList();
    }

    public async Task<List<AccountTransaction>> GetByTeamAsync(Guid teamId, bool withoutAccount, CancellationToken ct = default)
    {
        var entities = await db.AccountTransactions.AsNoTracking()
            .Where(x => x.TeamId == teamId && (!withoutAccount || x.AccountId == null))
            .OrderByDescending(x => x.OccurredOn)
            .ThenByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        return entities.Select(x => x.ToDomain()).ToList();
    }

    public async Task<AccountTransaction?> GetAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await db.AccountTransactions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return entity?.ToDomain();
    }

    public async Task<AccountTransaction> CreateAsync(AccountTransaction transaction, CancellationToken ct = default)
    {
        var entity = transaction.ToEntity();
        await db.AccountTransactions.AddAsync(entity, ct);
        return entity.ToDomain();
    }

    public async Task<AccountTransaction?> UpdateAsync(AccountTransaction transaction, CancellationToken ct = default)
    {
        await db.FlushBeforeSetBasedAsync(ct);
        int affected;
        try
        {
            affected = await db.AccountTransactions
                .Where(x => x.Id == transaction.Id.Id && x.TeamId == transaction.TeamId.Id && x.Version == transaction.Version)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(x => x.AccountId, transaction.AccountId == null ? (Guid?)null : transaction.AccountId.Id)
                    .SetProperty(x => x.CategoryId, transaction.CategoryId == null ? (Guid?)null : transaction.CategoryId.Id)
                    .SetProperty(x => x.Title, transaction.Title)
                    .SetProperty(x => x.Amount, transaction.Amount)
                    .SetProperty(x => x.Kind, transaction.Kind)
                    .SetProperty(x => x.AmountRub, transaction.AmountRub)
                    .SetProperty(x => x.OccurredOn, transaction.OccurredOn)
                    .SetProperty(x => x.UpdatedAt, transaction.UpdatedAt)
                    .SetProperty(x => x.Version, x => x.Version + 1), ct);
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == Npgsql.PostgresErrorCodes.ForeignKeyViolation)
        {
            return null;
        }
        db.DetachTracked<AccountTransactionEntity>(x => x.Id == transaction.Id.Id);
        return affected == 1 ? await GetAsync(transaction.Id.Id, ct) : null;
    }

    public async Task<bool> DeleteAsync(Guid id, long version, CancellationToken ct = default)
    {
        await db.FlushBeforeSetBasedAsync(ct);
        var affected = await db.AccountTransactions.Where(x => x.Id == id && x.Version == version).ExecuteDeleteAsync(ct);
        db.DetachTracked<AccountTransactionEntity>(x => x.Id == id);
        return affected == 1;
    }

    private IQueryable<AccountTransactionEntity> Filter(Guid teamId, TransactionFilter filter)
    {
        var query = db.AccountTransactions.AsNoTracking().Where(x => x.TeamId == teamId);
        if (filter.From.HasValue) query = query.Where(x => x.OccurredOn >= filter.From.Value);
        if (filter.To.HasValue) query = query.Where(x => x.OccurredOn <= filter.To.Value);
        if (filter.AccountId.HasValue) query = query.Where(x => x.AccountId == filter.AccountId.Value);
        if (filter.WithoutAccount) query = query.Where(x => x.AccountId == null);
        if (filter.CategoryId.HasValue) query = query.Where(x => x.CategoryId == filter.CategoryId.Value);
        if (filter.WithoutCategory) query = query.Where(x => x.CategoryId == null);
        if (filter.CreatorId.HasValue) query = query.Where(x => x.CreatorId == filter.CreatorId.Value);
        if (filter.Kind.HasValue) query = query.Where(x => x.Kind == filter.Kind.Value);
        if (filter.Scope.HasValue) query = query.Where(x => x.Account != null && x.Account.Scope == filter.Scope.Value);
        return query;
    }

    private static IOrderedQueryable<AccountTransactionEntity> Ordered(IQueryable<AccountTransactionEntity> query)
        => query.OrderByDescending(x => x.OccurredOn).ThenByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id);

    public async Task<List<AccountTransaction>> QueryAsync(Guid teamId, TransactionFilter filter, CancellationToken ct = default)
        => (await Ordered(Filter(teamId, filter)).ToListAsync(ct)).Select(x => x.ToDomain()).ToList();

    public async Task<PagedResult<AccountTransaction>> GetPageAsync(Guid teamId, TransactionFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        await using var snapshot = db.Database.CurrentTransaction == null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var query = Filter(teamId, filter);
        var count = await query.CountAsync(ct);
        var entities = await Ordered(query).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        if (snapshot != null) await snapshot.CommitAsync(ct);
        return new(entities.Select(x => x.ToDomain()).ToList(), page, pageSize, count);
    }

    public async Task<TransactionAnalytics> GetAnalyticsAsync(Guid teamId, TransactionFilter filter, CancellationToken ct = default)
    {
        await using var snapshot = db.Database.CurrentTransaction == null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var all = Filter(teamId, filter);
        var flow = all.Where(x => x.Kind == AccountTransactionKind.Income || x.Kind == AccountTransactionKind.Expense);
        var valued = flow.Where(x => x.AmountRub != null);
        var operationCount = await flow.CountAsync(ct);
        var valuedCount = await valued.CountAsync(ct);
        var approximateCount = await valued.CountAsync(x => x.IsRateApproximate, ct);
        var income = await valued.Where(x => x.Kind == AccountTransactionKind.Income).SumAsync(x => x.AmountRub, ct) ?? 0m;
        var expense = -(await valued.Where(x => x.Kind == AccountTransactionKind.Expense).SumAsync(x => x.AmountRub, ct) ?? 0m);
        var transfers = await all.CountAsync(x => x.Kind == AccountTransactionKind.Transfer, ct);
        var adjustments = await all.CountAsync(x => x.Kind == AccountTransactionKind.Adjustment, ct);
        var categoryRows = await flow.GroupBy(x => x.CategoryId).Select(g => new
        {
            CategoryId = g.Key, OperationCount = g.Count(),
            IncomeRub = g.Where(x => x.Kind == AccountTransactionKind.Income).Sum(x => x.AmountRub) ?? 0m,
            ExpenseRub = -(g.Where(x => x.Kind == AccountTransactionKind.Expense).Sum(x => x.AmountRub) ?? 0m)
        }).OrderByDescending(x => x.ExpenseRub).ThenBy(x => x.CategoryId).ToListAsync(ct);
        var categories = categoryRows.Select(x => new CategoryCashFlow(x.CategoryId, x.OperationCount, x.IncomeRub, x.ExpenseRub)).ToList();
        var dailyRows = await flow.GroupBy(x => x.OccurredOn).Select(g => new
        {
            Date = g.Key, OperationCount = g.Count(),
            IncomeRub = g.Where(x => x.Kind == AccountTransactionKind.Income).Sum(x => x.AmountRub) ?? 0m,
            ExpenseRub = -(g.Where(x => x.Kind == AccountTransactionKind.Expense).Sum(x => x.AmountRub) ?? 0m)
        }).OrderBy(x => x.Date).ToListAsync(ct);
        var daily = dailyRows.Select(x => new DailyCashFlow(x.Date, x.OperationCount, x.IncomeRub, x.ExpenseRub)).ToList();
        if (snapshot != null) await snapshot.CommitAsync(ct);
        return new(filter.From, filter.To, income, expense, operationCount, valuedCount,
            operationCount - valuedCount, approximateCount, transfers, adjustments, categories, daily);
    }
}
