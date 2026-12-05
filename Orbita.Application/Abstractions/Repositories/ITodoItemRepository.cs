using Orbita.Domain.Entities;

namespace Orbita.Application.Abstractions.Repositories;

public interface ITodoItemRepository
{
    Task LockTeamAsync(Guid teamId, CancellationToken ct = default);
    Task<TodoItem?> GetAsync(Guid id, CancellationToken ct = default);
    Task<TodoItem?> GetByBacklogIdAsync(Guid backlogId, CancellationToken ct = default);
    Task<List<TodoItem>> GetByBacklogIdBatchAsync(IEnumerable<Guid> backlogId, CancellationToken ct = default);
    Task<TodoItem> CreateAsync(TodoItem item, CancellationToken ct = default);
    Task<TodoItem?> UpdateAsync(TodoItem item, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task DeleteBatchAsync(IEnumerable<Guid> id, CancellationToken ct = default);
    Task<int> GetMaxSortOrderAsync(Guid teamId, Guid columnId, CancellationToken ct = default);

    /// <summary>
    /// Moves the identified card in its team. Neighbour IDs take precedence over the legacy full-list index.
    /// Returns false if the target position or neighbouring card is unavailable.
    /// </summary>
    Task<bool> MoveCardAsync(Guid teamId, Guid taskId, Guid toColumnId, int toIndex, Guid? beforeTaskId = null, Guid? afterTaskId = null, CancellationToken ct = default);

    /// <summary>
    /// Moves a card to the end of the target column.
    /// </summary>
    Task MoveCardToEndAsync(Guid teamId, Guid taskId, Guid targetColumnId, CancellationToken ct = default);
}
