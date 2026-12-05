using Orbita.Domain.Entities;
using Orbita.Application.Models;

namespace Orbita.Application.Abstractions.Repositories;

public interface IAccountTransactionRepository
{
    Task<bool> HasTransactionsAsync(Guid accountId, CancellationToken ct = default);
    Task<List<AccountTransaction>> GetByAccountAsync(Guid accountId, CancellationToken ct = default);
    Task<List<AccountTransaction>> GetByTeamAsync(Guid teamId, bool withoutAccount, CancellationToken ct = default);
    Task<AccountTransaction?> GetAsync(Guid id, CancellationToken ct = default);
    Task<AccountTransaction> CreateAsync(AccountTransaction transaction, CancellationToken ct = default);
    Task<AccountTransaction?> UpdateAsync(AccountTransaction transaction, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, long version, CancellationToken ct = default);
    Task<List<AccountTransaction>> QueryAsync(Guid teamId, TransactionFilter filter, CancellationToken ct = default);
    Task<PagedResult<AccountTransaction>> GetPageAsync(Guid teamId, TransactionFilter filter, int page, int pageSize, CancellationToken ct = default);
    Task<TransactionAnalytics> GetAnalyticsAsync(Guid teamId, TransactionFilter filter, CancellationToken ct = default);
}
