using Orbita.Domain.Entities;

namespace Orbita.Application.Abstractions.Repositories;

public interface IFinanceBalanceRepository
{
    Task<FinanceBalance?> GetAsync(Guid teamId, CancellationToken ct = default);
    Task<List<FinanceBalance>> GetAllAsync(CancellationToken ct = default);
    Task<FinanceBalance> CreateAsync(FinanceBalance balance, CancellationToken ct = default);

    /// <summary>
    /// Возвращает баланс команды, создавая строку, если её ещё нет.
    /// Вызывать до открытия транзакции: это подготовительный шаг, а не часть денежной операции.
    /// </summary>
    Task<FinanceBalance> EnsureAsync(Guid teamId, CancellationToken ct = default);

    /// <summary>
    /// Атомарно изменяет баланс одним UPDATE (Balance = Balance + delta), без read-modify-write,
    /// поэтому параллельные операции не затирают друг друга. null — строки баланса нет.
    /// </summary>
    Task<FinanceBalance?> AdjustAsync(Guid teamId, long delta, CancellationToken ct = default);

    /// <summary>
    /// Закрывает месяц: переносит текущий баланс в PreviousMonthBalance, не трогая сам баланс.
    /// Идемпотентно — повторный вызов за тот же месяц не проходит по условию.
    /// </summary>
    Task<bool> CloseMonthAsync(Guid teamId, DateTime currentMonthStart, CancellationToken ct = default);
}
