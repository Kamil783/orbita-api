using Orbita.Domain.Entities;

namespace Orbita.Application.Abstractions.Repositories;

public interface IAccountRepository
{
    Task<List<Account>> GetByTeamAsync(Guid teamId, CancellationToken ct = default, bool includeArchived = false);
    Task<Account?> GetAsync(Guid id, CancellationToken ct = default);
    Task<bool> RequiresWholeKopecksAsync(Guid id, CancellationToken ct = default);
    Task<Account> CreateAsync(Account account, CancellationToken ct = default);

    /// <summary>
    /// Абсолютное обновление полей счёта - для правок, которые задаёт пользователь.
    /// Для движения денег использовать <see cref="AdjustBalanceAsync"/>.
    /// </summary>
    Task<Account?> UpdateAsync(Account account, bool updateName, bool updateIncludeInTotal, bool updateArchived, CancellationToken ct = default);

    /// <summary>
    /// Атомарно изменяет баланс одним UPDATE (Balance = Balance + delta): параллельные
    /// операции по счёту не затирают друг друга. null - счёта нет.
    /// </summary>
    Task<Account?> AdjustBalanceAsync(Guid id, decimal delta, CancellationToken ct = default);

    /// <summary>Applies a delta only when the resulting balance is not below the minimum.</summary>
    Task<Account?> AdjustBalanceWithFloorAsync(Guid id, decimal delta, decimal minimumBalance, CancellationToken ct = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
