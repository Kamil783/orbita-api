using Orbita.Domain.Entities;

namespace Orbita.Application.Abstractions.Repositories;

public interface ISavingsGoalRepository
{
    Task<bool> IsLinkedAccountAsync(Guid accountId, CancellationToken ct = default);
    Task<SavingsGoal?> GetAsync(Guid id, CancellationToken ct = default);
    /// <summary>Serializes fund movements and closure of a goal within the caller's transaction.</summary>
    Task<SavingsGoal?> GetForUpdateAsync(Guid id, CancellationToken ct = default);
    Task<List<SavingsGoal>> GetByTeamAsync(Guid teamId, CancellationToken ct = default);
    Task<SavingsGoal> CreateAsync(SavingsGoal goal, CancellationToken ct = default);

    /// <summary>
    /// Обновляет название и цель. Накопленную сумму не трогает - она меняется только
    /// через <see cref="AdjustCurrentAsync"/>. null, если цели нет или target уже меньше
    /// накопленного (параллельное пополнение). Для привязанных целей сумма берётся со счёта.
    /// </summary>
    Task<SavingsGoal?> UpdateDetailsAsync(Guid id, string name, long target, CancellationToken ct = default);

    /// <summary>
    /// Атомарно изменяет накопленную сумму одним UPDATE. Для списания (delta &lt; 0) условие
    /// проверяется в самом UPDATE, поэтому уйти в минус нельзя. null - цели нет либо
    /// на ней недостаточно средств.
    /// </summary>
    Task<SavingsGoal?> AdjustCurrentAsync(Guid id, long delta, CancellationToken ct = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
