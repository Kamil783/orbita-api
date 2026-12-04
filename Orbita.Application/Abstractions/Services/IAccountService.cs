using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;
using Orbita.Application.Models;
using Orbita.Domain.Enums;

namespace Orbita.Application.Abstractions.Services;

public interface IAccountService
{
    Task<Result<List<Account>>> GetAsync(Guid userId, CancellationToken ct = default, bool includeArchived = false);

    Task<Result<Account>> GetDefaultAsync(Guid userId, CancellationToken ct = default);
    Task<Result<Account>> SetDefaultAsync(Guid userId, Guid accountId, CancellationToken ct = default);

    Task<Result<Account>> CreateAsync(Guid userId, string name, string currencyCode, decimal balance, AccountScope scope, CancellationToken ct = default, bool includeInTotal = true);

    Task<Result<Account>> UpdateAsync(
        Guid userId, Guid accountId,
        string? name, string? currencyCode, decimal? balance,
        CancellationToken ct = default, bool? includeInTotal = null, bool? isArchived = null);

    Task<Result> DeleteAsync(Guid userId, Guid accountId, CancellationToken ct = default);

    /// <summary>
    /// Возвращает счета команды + общую сумму в рублях. Если у валюты нет курса -
    /// конвертация для этого счёта возвращается как null, и он не учитывается в TotalRub.
    /// </summary>
    Task<Result<AccountsTotal>> GetTotalAsync(Guid userId, CancellationToken ct = default);
    Task<Result<IReadOnlyList<BalanceSnapshot>>> GetBalanceHistoryAsync(Guid userId, int take = 24, CancellationToken ct = default);

    Task<Result<List<AccountTransaction>>> QueryTransactionsAsync(Guid userId, TransactionFilter filter, CancellationToken ct = default);
    Task<Result<PagedResult<AccountTransaction>>> GetTransactionPageAsync(Guid userId, TransactionFilter filter, int page, int pageSize, CancellationToken ct = default);
    Task<Result<TransactionAnalytics>> GetAnalyticsAsync(Guid userId, TransactionFilter filter, CancellationToken ct = default);

    Task<Result<List<AccountTransaction>>> GetTransactionsAsync(Guid userId, Guid? accountId, bool withoutAccount, CancellationToken ct = default);

    Task<Result<AccountTransaction>> CreateTransactionAsync(
        Guid userId, Guid? accountId, Guid? categoryId,
        string title, decimal amount, DateOnly? occurredOn, string? currencyCode,
        CancellationToken ct = default);

    /// <summary>Applies a signed delta and records an adjustment in one transaction.</summary>
    Task<Result<AccountTransaction>> CreateAdjustmentAsync(
        Guid userId, Guid accountId, string title, decimal amount, DateOnly? occurredOn,
        CancellationToken ct = default);

    Task<Result<AccountTransfer>> CreateTransferAsync(
        Guid userId, Guid fromAccountId, Guid toAccountId, string title,
        decimal fromAmount, decimal toAmount, DateOnly? occurredOn, CancellationToken ct = default);

    Task<Result<AccountTransaction>> UpdateTransactionAsync(
        Guid userId, Guid transactionId,
        Guid? categoryId, string? title, decimal? amount, DateOnly? occurredOn,
        CancellationToken ct = default, long? expectedVersion = null,
        TransactionSourceChange? sourceChange = null, bool updateCategory = true);

    Task<Result> DeleteTransactionAsync(Guid userId, Guid transactionId, CancellationToken ct = default, long? expectedVersion = null);
}
