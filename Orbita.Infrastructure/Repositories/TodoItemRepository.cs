using Npgsql;
using Orbita.Application.Exceptions;
using Microsoft.EntityFrameworkCore;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Domain.Entities;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Entities.Mapping;
using Orbita.Infrastructure.Extensions;
using Orbita.Infrastructure.Persistence;

namespace Orbita.Infrastructure.Repositories;

public class TodoItemRepository(OrbitaDbContext db) : ITodoItemRepository
{
    public async Task LockTeamAsync(Guid teamId, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Board changes require a transaction.");
        // A transaction-local setting must not leak through the connection pool. Restore the
        // caller's timeout after acquiring the team row, so other statements keep their own policy.
        var previousTimeout = await db.Database.SqlQueryRaw<string>(
            "SELECT current_setting('lock_timeout') AS \"Value\"").SingleAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s';", ct);
        try
        {
            _ = await db.Teams.FromSqlInterpolated($"SELECT * FROM \"Teams\" WHERE \"Id\" = {teamId} FOR NO KEY UPDATE")
                .AsNoTracking().SingleAsync(ct);
        }
        catch (Exception ex) when (IsTeamLockTimeout(ex))
        {
            ct.ThrowIfCancellationRequested();
            // Do not continue SQL in the failed transaction. UnitOfWork rolls it back;
            // only then may the API turn this expected contention into HTTP 409.
            throw new TaskBoardBusyException(ex);
        }
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT set_config('lock_timeout', {previousTimeout}, true);", ct);
    }

    // EF/Npgsql's non-retrying execution strategy wraps transient SQL errors from queries.
    private static bool IsTeamLockTimeout(Exception ex)
        => ex is PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable }
            or InvalidOperationException { InnerException: PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable } };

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
    /// Удаляет карточку и уплотняет порядок одной транзакцией.
    /// Изменения применяются сразу; SaveChanges от вызывающего кода не требуется.
    /// </remarks>
    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var target = await db.TodoItems
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.TeamId, x.ColumnId, x.SortOrder })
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
            .Where(x => x.TeamId == target.TeamId && x.ColumnId == target.ColumnId && x.SortOrder > target.SortOrder)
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
            .Select(x => new { x.TeamId, x.ColumnId })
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
        foreach (var column in affectedColumnIds)
        {
            var remaining = await db.TodoItems
                .Where(x => x.TeamId == column.TeamId && x.ColumnId == column.ColumnId)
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

    public async Task<int> GetMaxSortOrderAsync(Guid teamId, Guid columnId, CancellationToken ct = default)
        => await db.TodoItems.Where(x => x.TeamId == teamId && x.ColumnId == columnId)
            .MaxAsync(x => (int?)x.SortOrder, ct) ?? -1;

    public async Task<bool> MoveCardAsync(Guid teamId, Guid taskId, Guid toColumnId, int toIndex,
        Guid? beforeTaskId = null, Guid? afterTaskId = null, CancellationToken ct = default)
    {
        var item = await db.TodoItems.SingleOrDefaultAsync(x => x.Id == taskId && x.TeamId == teamId, ct);
        if (item is null) return false;
        var source = await db.TodoItems.Where(x => x.TeamId == teamId && x.ColumnId == item.ColumnId && x.Id != taskId)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(ct);
        var target = item.ColumnId == toColumnId ? source
            : await db.TodoItems.Where(x => x.TeamId == teamId && x.ColumnId == toColumnId && x.Id != taskId)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(ct);
        if (beforeTaskId.HasValue || afterTaskId.HasValue)
        {
            if (beforeTaskId.HasValue && afterTaskId.HasValue) return false;
            var anchor = beforeTaskId ?? afterTaskId;
            var index = target.FindIndex(x => x.Id == anchor);
            if (index < 0) return false;
            toIndex = index + (afterTaskId.HasValue ? 1 : 0);
        }
        if (toIndex < 0 || toIndex > target.Count) return false;
        for (var i = 0; i < source.Count; i++) source[i].SortOrder = i;
        target.Insert(toIndex, item);
        item.ColumnId = toColumnId;
        item.UpdatedAtUtc = DateTime.UtcNow;
        for (var i = 0; i < target.Count; i++) target[i].SortOrder = i;
        return true;
    }

    public async Task MoveCardToEndAsync(Guid teamId, Guid taskId, Guid targetColumnId, CancellationToken ct = default)
    {
        var count = await db.TodoItems.CountAsync(x => x.TeamId == teamId && x.ColumnId == targetColumnId && x.Id != taskId, ct);
        if (!await MoveCardAsync(teamId, taskId, targetColumnId, count, ct: ct))
            throw new InvalidOperationException("The card is no longer available.");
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
