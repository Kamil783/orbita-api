using Orbita.Domain.Entities;

namespace Orbita.Application.Abstractions.Repositories;

public interface IRecurringTaskRepository
{
    Task<List<RecurringTask>> GetByTeamAsync(Guid teamId, CancellationToken ct = default);
    Task<RecurringTask?> GetAsync(Guid id, CancellationToken ct = default);
    /// <summary>Читает актуальную задачу с блокировкой строки до конца текущей транзакции.</summary>
    Task<RecurringTask?> GetForUpdateAsync(Guid id, CancellationToken ct = default);
    Task<RecurringTask> CreateAsync(RecurringTask task, CancellationToken ct = default);
    Task<RecurringTask> UpdateAsync(RecurringTask task, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    /// <summary>
    /// Сбрасывает выполнение прошлого месячного цикла. Для старых записей без LastResetAt
    /// используется UpdatedAt. Возвращает количество затронутых записей.
    /// </summary>
    Task<int> ResetCompletedForCycleAsync(DateTime cycleStart, DateTime utcNow, CancellationToken ct = default);

    /// <summary>
    /// Возвращает невыполненные задачи со сроком сегодня или ранее,
    /// по которым сегодня ещё не отправляли уведомление.
    /// </summary>
    Task<List<RecurringTask>> GetDueNotNotifiedTodayAsync(DateTime utcNow, CancellationToken ct = default);
}
