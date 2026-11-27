using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Domain.Entities;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Entities.Mapping;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;
using System.Threading.Tasks;

namespace Orbita.Infrastructure.Repositories;

public class TodoItemRepository(OrbitaDbContext db) : ITodoItemRepository
{
    public async Task<TodoItem?> GetAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await db.TodoItems
            .Include(x => x.Assignees)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        return entity?.ToDomain();
    }

    public async Task<TodoItem?> GetByBacklogIdAsync(Guid backlogId, CancellationToken ct = default)
    {
        var entity = await db.TodoItems
            .Include(x => x.Assignees)
            .FirstOrDefaultAsync(x => x.BacklogId == backlogId, ct);

        return entity?.ToDomain();
    }

    public async Task<List<TodoItem>> GetByBacklogIdBatchAsync(IEnumerable<Guid> backlogId, CancellationToken ct = default)
    {
        var entity = await db.TodoItems
            .Include(x => x.Assignees)
            .Where(x => x.BacklogId.HasValue && backlogId.Contains(x.BacklogId.Value))
            .ToListAsync(ct);

        return entity.Select(e => e.ToDomain()).ToList();
    }

    public async Task<TodoItem> CreateAsync(TodoItem item, CancellationToken ct = default)
    {
        var entity = item.ToEntity();

        await db.TodoItems.AddAsync(entity, ct);

        return entity.ToDomain();
    }

    public async Task<TodoItem?> UpdateAsync(TodoItem item, CancellationToken ct = default)
    {
        var entity = await db.TodoItems
             .Include(x => x.Assignees)
             .FirstOrDefaultAsync(x => x.Id == item.Id.Id, ct);

        if (entity is null)
        {
            return null;
        }

        MapToExistingEntity(item, entity);

        return entity.ToDomain();
    }

    /// <remarks>
    /// Полностью set-based: удаление и сдвиг SortOrder применяются сразу и в одной
    /// транзакции, поэтому SaveChanges от вызывающего не требуется. Смешивать здесь
    /// трекер с ExecuteUpdate нельзя — отложенное удаление ушло бы в чужую транзакцию.
    /// </remarks>
    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var target = await db.TodoItems
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.ColumnId, x.SortOrder })
            .FirstOrDefaultAsync(ct);

        if (target is null)
            return;

        await using var tx = await db.BeginLocalTransactionAsync(ct);
        await db.FlushBeforeSetBasedAsync(ct);

        await db.TodoItems
            .Where(x => x.Id == id)
            .ExecuteDeleteAsync(ct);

        db.DetachTracked<TodoItemEntity>(x => x.Id == id);

        // Shift down all items that came after the deleted one in the same column
        await db.TodoItems
            .Where(x => x.ColumnId == target.ColumnId && x.SortOrder > target.SortOrder)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.SortOrder, x => x.SortOrder - 1), ct);

        await tx.CommitAsync(ct);
    }

    /// <inheritdoc cref="DeleteAsync"/>
    public async Task DeleteBatchAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0)
            return;

        // Collect affected columns before deleting
        var affectedColumnIds = await db.TodoItems
            .Where(x => idList.Contains(x.Id))
            .Select(x => x.ColumnId)
            .Distinct()
            .ToListAsync(ct);

        await using var tx = await db.BeginLocalTransactionAsync(ct);
        await db.FlushBeforeSetBasedAsync(ct);

        await db.TodoItems
            .Where(x => idList.Contains(x.Id))
            .ExecuteDeleteAsync(ct);

        // ExecuteDelete обходит трекер: отцепляем удалённые, чтобы перепаковка порядка
        // ниже их не увидела. Остальные изменения вызывающего при этом не теряются.
        db.DetachTracked<TodoItemEntity>(x => idList.Contains(x.Id));

        // Re-pack sort orders (0, 1, 2, …) for each affected column
        foreach (var columnId in affectedColumnIds)
        {
            var remaining = await db.TodoItems
                .Where(x => x.ColumnId == columnId)
                .OrderBy(x => x.SortOrder)
                .ToListAsync(ct);

            for (var i = 0; i < remaining.Count; i++)
                remaining[i].SortOrder = i;
        }

        // Свой flush: перепаковка должна попасть в ту же локальную транзакцию,
        // что и ExecuteDelete выше, а не уехать в SaveChanges вызывающего.
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }

    public async Task<int> GetMaxSortOrderAsync(Guid columnId, CancellationToken ct = default)
    {
        var hasItems = await db.TodoItems.AnyAsync(x => x.ColumnId == columnId, ct);
        if (!hasItems)
            return -1;

        return await db.TodoItems
            .Where(x => x.ColumnId == columnId)
            .MaxAsync(x => x.SortOrder, ct);
    }

    public async Task<bool> MoveCardAsync(
        Guid taskId, Guid fromColumnId, Guid toColumnId,
        int fromIndex, int toIndex, CancellationToken ct = default)
    {
        var sourceItems = await db.TodoItems
            .Where(x => x.ColumnId == fromColumnId)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(ct);

        if (fromIndex < 0 || fromIndex >= sourceItems.Count)
            return false;

        if (sourceItems[fromIndex].Id != taskId)
            return false;

        var movedEntity = sourceItems[fromIndex];
        sourceItems.RemoveAt(fromIndex);

        if (fromColumnId == toColumnId)
        {
            if (toIndex < 0 || toIndex > sourceItems.Count)
                return false;

            sourceItems.Insert(toIndex, movedEntity);

            for (var i = 0; i < sourceItems.Count; i++)
                sourceItems[i].SortOrder = i;
        }
        else
        {
            for (var i = 0; i < sourceItems.Count; i++)
                sourceItems[i].SortOrder = i;

            var targetItems = await db.TodoItems
                .Where(x => x.ColumnId == toColumnId)
                .OrderBy(x => x.SortOrder)
                .ToListAsync(ct);

            if (toIndex < 0 || toIndex > targetItems.Count)
                return false;

            movedEntity.ColumnId = toColumnId;
            targetItems.Insert(toIndex, movedEntity);

            for (var i = 0; i < targetItems.Count; i++)
                targetItems[i].SortOrder = i;
        }

        return true;
    }

    /// <inheritdoc cref="DeleteAsync"/>
    public async Task MoveCardToEndAsync(Guid taskId, Guid targetColumnId, CancellationToken ct = default)
    {
        var entity = await db.TodoItems.FirstOrDefaultAsync(x => x.Id == taskId, ct);
        if (entity is null)
            return;

        var sourceColumnId = entity.ColumnId;
        var sourceOrder = entity.SortOrder;

        var maxSort = await GetMaxSortOrderAsync(targetColumnId, ct);

        await using var tx = await db.BeginLocalTransactionAsync(ct);

        entity.ColumnId = targetColumnId;
        // If moving within the same column, the card will be last — account for the gap left behind
        entity.SortOrder = sourceColumnId == targetColumnId ? maxSort : maxSort + 1;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        // Свой flush: перемещение должно попасть в ту же локальную транзакцию,
        // что и уплотнение колонки ниже.
        await db.FlushBeforeSetBasedAsync(ct);

        // Compact the source column if the card moved to a different column
        if (sourceColumnId != targetColumnId)
        {
            await db.TodoItems
                .Where(x => x.ColumnId == sourceColumnId && x.SortOrder > sourceOrder)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SortOrder, x => x.SortOrder - 1), ct);
        }

        await tx.CommitAsync(ct);
    }

    private static void MapToExistingEntity(TodoItem source, TodoItemEntity target)
    {
        target.Title = source.Title;
        target.TaskStatus = source.TaskStatus;
        target.TaskPriority = source.TaskPriority;
        target.CreatorId = source.CreatorId.Id;
        target.TeamId = source.TeamId.Id;
        target.ColumnId = source.ColumnId.Id;
        target.UpdatedAtUtc = source.UpdatedAtUtc;
        target.DeadlineUtc = source.DeadlineUtc;
        target.ProgressPct = source.ProgressPct;
        target.BacklogId = source.BacklogId?.Id;
        target.CompletedText = source.CompletedText;
        target.SortOrder = source.SortOrder;

        target.Assignees.Clear();

        foreach(var item in source.Assignees)
        {
            target.Assignees.Add(new TodoItemAssigneeEntity
            {
                TodoItemId = target.Id,
                UserId = item.Id
            });
        }
    }
}
