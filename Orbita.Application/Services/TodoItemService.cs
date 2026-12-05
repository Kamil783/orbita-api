using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;

namespace Orbita.Application.Services;

public class TodoItemService(
    ITodoItemRepository todoItemRepository,
    IColumnRepository columnRepository,
    IBacklogTaskRepository backlogRepository,
    IWeekRepository weekRepository,
    ITeamProvider teamProvider,
    IUnitOfWork unitOfWork) : ITodoItemService
{
    public async Task<Result<List<Column>>> GetWeeklyBoardAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return Result<List<Column>>.Ok((await columnRepository.GetAllWithItemsAsync(teamId, ct)).ToList());
    }

    public async Task<Result> MoveAsync(Guid userId, Guid taskId, Guid fromColumnId, Guid toColumnId,
        int fromIndex, int toIndex, CancellationToken ct = default, Guid? beforeTaskId = null, Guid? afterTaskId = null)
    {
        if (toIndex < 0 || beforeTaskId.HasValue && afterTaskId.HasValue)
            return Result.Fail("Specify a non-negative position or one neighbouring card.", ErrorType.Validation);
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            await todoItemRepository.LockTeamAsync(teamId, token);
            var item = await todoItemRepository.GetAsync(taskId, token);
            if (item is null) return Result.NotFound("Task not found.");
            if (item.TeamId.Id != teamId) return Result.Forbidden("Access denied.");
            var source = await columnRepository.GetAsync(fromColumnId, token);
            var target = await columnRepository.GetAsync(toColumnId, token);
            if (source is null || target is null) return Result.NotFound("Column not found.");
            if (!Accessible(source, teamId) || !Accessible(target, teamId))
                return Result.Forbidden("The column belongs to another team.");
            // TaskId is authoritative. Legacy clients send indices from a filtered board,
            // and their separate completion request may already have moved the card.
            if (!await todoItemRepository.MoveCardAsync(teamId, taskId, toColumnId, toIndex, beforeTaskId, afterTaskId, token))
                return Result.Conflict("The target position is no longer available. Reload the board.");
            return await SynchronizeAsync(item, target, token);
        }, ct);
    }

    public async Task<Result> MoveToAsync(Guid userId, Guid taskId, Guid targetColumnId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            await todoItemRepository.LockTeamAsync(teamId, token);
            var item = await todoItemRepository.GetAsync(taskId, token);
            if (item is null) return Result.NotFound("Task not found.");
            if (item.TeamId.Id != teamId) return Result.Forbidden("Access denied.");
            var target = await columnRepository.GetAsync(targetColumnId, token);
            if (target is null) return Result.NotFound("Target column not found.");
            if (!Accessible(target, teamId)) return Result.Forbidden("The column belongs to another team.");
            await todoItemRepository.MoveCardToEndAsync(teamId, taskId, targetColumnId, token);
            return await SynchronizeAsync(item, target, token);
        }, ct);
    }

    private async Task<Result> SynchronizeAsync(TodoItem original, Column target, CancellationToken ct)
    {
        // Re-read the new position; do not overwrite its sort order with the original item.
        var item = (await todoItemRepository.GetAsync(original.Id.Id, ct))!;
        item.SetStatus(target.Status);
        await todoItemRepository.UpdateAsync(item, ct);
        if (item.BacklogId is not null)
        {
            var task = await backlogRepository.GetAsync(item.BacklogId.Id, ct);
            if (task is null || task.TeamId.Id != item.TeamId.Id || task.IsArchived)
                return Result.Conflict("The linked backlog task is unavailable.");
            task.SetCompleted(target.Status == TodoItemStatus.Done);
            task.SetInWeek(true);
            await backlogRepository.UpdateAsync(task, ct);
        }
        return Result.Ok();
    }

    public async Task<Result> DeleteAsync(Guid userId, Guid taskId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            await todoItemRepository.LockTeamAsync(teamId, token);
            var item = await todoItemRepository.GetAsync(taskId, token);
            if (item is null) return Result.NotFound("Task not found.");
            if (item.TeamId.Id != teamId) return Result.Forbidden("Access denied.");
            await todoItemRepository.DeleteAsync(taskId, token);
            if (item.BacklogId is not null)
            {
                var task = await backlogRepository.GetAsync(item.BacklogId.Id, token);
                if (task is null || task.TeamId.Id != teamId)
                    return Result.Conflict("The linked backlog task is unavailable.");
                task.SetInWeek(false);
                await backlogRepository.UpdateAsync(task, token);
                var week = await weekRepository.GetCurrentAsync(teamId, token);
                if (week is not null)
                {
                    week.RemoveTask(task.Id);
                    await weekRepository.UpdateAsync(week, token);
                }
            }
            return Result.Ok();
        }, ct);
    }

    private static bool Accessible(Column column, Guid teamId) => column.TeamId is null || column.TeamId.Id == teamId;
}
