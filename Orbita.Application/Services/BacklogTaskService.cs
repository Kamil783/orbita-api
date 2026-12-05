using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Commands.BacklogTasks;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Application.Services;

public class BacklogTaskService(IBacklogTaskRepository backlogRepository, ITodoItemRepository todoItemRepository,
    IColumnRepository columnRepository, IWeekRepository weekRepository, ITeamProvider teamProvider,
    INotificationDispatcher notificationDispatcher, IUnitOfWork unitOfWork, ITodoItemService board,
    ITeamRepository teams) : IBacklogTaskService
{
    public async Task<Result<List<BacklogTask>>> GetAsync(Guid userId, CancellationToken ct = default)
        => Result<List<BacklogTask>>.Ok((await backlogRepository.GetByTeamAsync(await teamProvider.GetTeamIdAsync(userId, ct), ct)).ToList());

    public async Task<Result<BacklogTask>> CreateAsync(Guid currentUserId, CreateBacklogTaskCommand command, CancellationToken ct = default)
    {
        if (!Enum.TryParse<TodoItemPriority>(command.Priority, true, out var priority) || !Enum.IsDefined(priority))
            return Result<BacklogTask>.Fail("Invalid priority.", ErrorType.Validation);
        var teamId = await teamProvider.GetTeamIdAsync(currentUserId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            await todoItemRepository.LockTeamAsync(teamId, token);
            var assignees = (command.AssigneeIds ?? []).Distinct().ToArray();
            if (!await teams.AreMembersAsync(teamId, assignees, token))
                return Result<BacklogTask>.Fail("All assignees must belong to your team.", ErrorType.Validation);
            BacklogTask task;
            try
            {
                task = BacklogTask.Create(command.Title, priority, command.Description ?? string.Empty, new(currentUserId),
                    new(teamId), command.DueDate, command.EstimateMinutes, command.ProgressPct, assignees.Select(x => new UserId(x)), isRoutine: command.IsRoutine);
            }
            catch (ArgumentException ex) { return Result<BacklogTask>.Fail(ex.Message, ErrorType.Validation); }
            var created = await backlogRepository.CreateAsync(task, token);
            await NotifyAssignedAsync(assignees.Where(x => x != currentUserId).ToArray(), created, token);
            return Result<BacklogTask>.Ok(created);
        }, ct);
    }

    public async Task<Result<BacklogTask>> UpdateAsync(Guid userId, Guid backlogTaskId, UpdateBacklogTaskCommand command, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            await todoItemRepository.LockTeamAsync(teamId, token);
            var task = await backlogRepository.GetAsync(backlogTaskId, token);
            if (task is null) return Result<BacklogTask>.NotFound("Backlog task not found.");
            if (task.TeamId.Id != teamId) return Result<BacklogTask>.Forbidden("Access denied.");
            if (task.IsArchived) return Result<BacklogTask>.Conflict("An archived task cannot be edited.");
            if (command.Priority is not null && (!Enum.TryParse<TodoItemPriority>(command.Priority, true, out var value) || !Enum.IsDefined(value)))
                return Result<BacklogTask>.Fail("Invalid priority.", ErrorType.Validation);
            var previous = task.Assignees.Select(x => x.Id).ToHashSet();
            if (command.AssigneeIds is not null && !await teams.AreMembersAsync(teamId, command.AssigneeIds, token))
                return Result<BacklogTask>.Fail("All assignees must belong to your team.", ErrorType.Validation);
            try
            {
                if (command.Title is not null) task.SetTitle(command.Title);
                if (command.Description is not null) task.SetDescription(command.Description);
                if (command.Priority is not null) task.SetPriority(Enum.Parse<TodoItemPriority>(command.Priority, true));
                if (command.DueDate.HasValue) task.SetDueDate(command.DueDate);
                if (command.EstimateMinutes.HasValue) task.SetEstimateMinutes(command.EstimateMinutes);
                if (command.IsRoutine.HasValue) task.SetIsRoutine(command.IsRoutine.Value);
                if (command.ProgressPct.HasValue) task.SetProgressPct(command.ProgressPct);
                if (command.AssigneeIds is not null) task.SetAssignees(command.AssigneeIds.Distinct().Select(x => new UserId(x)));
            }
            catch (ArgumentException ex) { return Result<BacklogTask>.Fail(ex.Message, ErrorType.Validation); }
            var item = await todoItemRepository.GetByBacklogIdAsync(backlogTaskId, token);
            if (item is not null)
            {
                item.SyncFromBacklog(task);
                await todoItemRepository.UpdateAsync(item, token);
            }
            var updated = await backlogRepository.UpdateAsync(task, token);
            if (updated is null) return Result<BacklogTask>.NotFound("Backlog task not found.");
            await NotifyAssignedAsync(task.Assignees.Select(x => x.Id).Where(x => !previous.Contains(x) && x != userId).ToArray(), updated, token);
            return Result<BacklogTask>.Ok(updated);
        }, ct);
    }

    public async Task<Result<TodoItem>> MoveToWeekAsync(Guid userId, Guid backlogTaskId, Guid targetColumnId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            await todoItemRepository.LockTeamAsync(teamId, token);
            var task = await backlogRepository.GetAsync(backlogTaskId, token);
            if (task is null) return Result<TodoItem>.NotFound("Backlog task not found.");
            if (task.TeamId.Id != teamId) return Result<TodoItem>.Forbidden("Access denied.");
            if (task.IsArchived || task.IsCompleted) return Result<TodoItem>.Conflict("Only an active, unfinished task can be added to the board.");
            var target = await columnRepository.GetAsync(targetColumnId, token);
            if (target is null) return Result<TodoItem>.NotFound("Target column not found.");
            if (target.TeamId is not null && target.TeamId.Id != teamId) return Result<TodoItem>.Forbidden("The column belongs to another team.");
            if (await todoItemRepository.GetByBacklogIdAsync(backlogTaskId, token) is not null)
                return Result<TodoItem>.Conflict("The task is already on the board.");
            var maxSort = await todoItemRepository.GetMaxSortOrderAsync(teamId, targetColumnId, token);
            var item = TodoItem.Create(task.Title, task.Priority, new(userId), new(teamId), new(targetColumnId), maxSort + 1,
                task.DueDate, task.ProgressPct, task.Id, assignees: task.Assignees);
            item.SetStatus(target.Status);
            var created = await todoItemRepository.CreateAsync(item, token);
            task.SetInWeek(true);
            task.SetCompleted(target.Status == TodoItemStatus.Done);
            await backlogRepository.UpdateAsync(task, token);
            var current = await weekRepository.GetCurrentAsync(teamId, token);
            if (current is null)
            {
                var now = DateTime.UtcNow.Date;
                var monday = now.AddDays(-((7 + (int)now.DayOfWeek - (int)DayOfWeek.Monday) % 7));
                current = Week.Create(new(userId), new(teamId), monday, monday.AddDays(6));
                current.AddTask(task.Id);
                await weekRepository.CreateAsync(current, token);
            }
            else
            {
                current.AddTask(task.Id);
                await weekRepository.UpdateAsync(current, token);
            }
            return Result<TodoItem>.Ok(created);
        }, ct);
    }

    public async Task<Result> RemoveFromWeekAsync(Guid userId, Guid backlogTaskId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            await todoItemRepository.LockTeamAsync(teamId, token);
            var task = await backlogRepository.GetAsync(backlogTaskId, token);
            if (task is null) return Result.NotFound("Backlog task not found.");
            if (task.TeamId.Id != teamId) return Result.Forbidden("Access denied.");
            if (task.IsArchived) return Result.Conflict("An archived task cannot be changed.");
            var item = await todoItemRepository.GetByBacklogIdAsync(backlogTaskId, token);
            if (item is not null) return await board.DeleteAsync(userId, item.Id.Id, token);
            // Repair an old dangling InWeek flag even when there is no card left to delete.
            task.SetInWeek(false);
            await backlogRepository.UpdateAsync(task, token);
            var week = await weekRepository.GetCurrentAsync(teamId, token);
            if (week is not null) { week.RemoveTask(task.Id); await weekRepository.UpdateAsync(week, token); }
            return Result.Ok();
        }, ct);
    }

    public async Task<Result> SetDoneAsync(Guid userId, Guid backlogTaskId, bool done, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            await todoItemRepository.LockTeamAsync(teamId, token);
            var task = await backlogRepository.GetAsync(backlogTaskId, token);
            if (task is null) return Result.NotFound("Backlog task not found.");
            if (task.TeamId.Id != teamId) return Result.Forbidden("Access denied.");
            if (task.IsArchived) return Result.Conflict("An archived task cannot be changed.");
            var item = await todoItemRepository.GetByBacklogIdAsync(backlogTaskId, token);
            if (item is not null)
            {
                var current = await columnRepository.GetAsync(item.ColumnId.Id, token);
                if (current is null) return Result.Conflict("The task column is unavailable.");
                if ((current.Status == TodoItemStatus.Done) != done)
                {
                    var target = (await columnRepository.GetAllWithItemsAsync(teamId, token))
                        .FirstOrDefault(x => x.TeamId is null && x.Status == (done ? TodoItemStatus.Done : TodoItemStatus.Todo));
                    if (target is null) return Result.Conflict("The default task column is unavailable.");
                    return await board.MoveToAsync(userId, item.Id.Id, target.Id.Id, token);
                }
            }
            task.SetCompleted(done);
            await backlogRepository.UpdateAsync(task, token);
            return Result.Ok();
        }, ct);
    }

    public async Task<Result<TimeEntry>> AddTimeEntryAsync(Guid userId, Guid backlogTaskId, int minutes, string? description, CancellationToken ct = default)
    {
        if (minutes <= 0) return Result<TimeEntry>.Fail("Time spent must be a positive number of minutes.", ErrorType.Validation);
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            await todoItemRepository.LockTeamAsync(teamId, token);
            var task = await backlogRepository.GetAsync(backlogTaskId, token);
            if (task is null) return Result<TimeEntry>.NotFound("Backlog task not found.");
            if (task.TeamId.Id != teamId) return Result<TimeEntry>.Forbidden("Access denied.");
            if (task.IsArchived) return Result<TimeEntry>.Conflict("Time entries of an archived task cannot be changed.");
            var entry = TimeEntry.Create(new(backlogTaskId), new(userId), minutes, description);
            return Result<TimeEntry>.Ok(await backlogRepository.AddTimeEntryAsync(entry, token));
        }, ct);
    }

    public async Task<Result> DeleteTimeEntryAsync(Guid userId, Guid backlogTaskId, Guid entryId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            await todoItemRepository.LockTeamAsync(teamId, token);
            var task = await backlogRepository.GetAsync(backlogTaskId, token);
            if (task is null) return Result.NotFound("Backlog task not found.");
            if (task.TeamId.Id != teamId) return Result.Forbidden("Access denied.");
            if (task.IsArchived) return Result.Conflict("Time entries of an archived task cannot be changed.");
            return await backlogRepository.DeleteTimeEntryAsync(entryId, backlogTaskId, token)
                ? Result.Ok() : Result.NotFound("Time entry not found.");
        }, ct);
    }

    private async Task NotifyAssignedAsync(IReadOnlyCollection<Guid> recipients, BacklogTask task, CancellationToken ct)
    {
        if (recipients.Count == 0)
            return;

        var parts = new List<string> { $"Приоритет: {PriorityToRu(task.Priority)}" };
        if (task.DueDate.HasValue)
            parts.Add($"срок: {task.DueDate.Value:dd.MM.yyyy}");
        if (task.EstimateMinutes.HasValue && task.EstimateMinutes.Value > 0)
            parts.Add($"оценка: {FormatEstimate(task.EstimateMinutes.Value)}");

        var message = $"Вам назначена задача «{task.Title}». {string.Join(", ", parts)}.";

        foreach (var userId in recipients)
        {
            await notificationDispatcher.SendAsync(
                userId,
                NotificationType.Task,
                title: "Новая задача",
                message: message,
                pushOverHub: true,
                ct);
        }
    }

    private static string PriorityToRu(TodoItemPriority priority) => priority switch
    {
        TodoItemPriority.Low => "низкий",
        TodoItemPriority.Medium => "средний",
        TodoItemPriority.High => "высокий",
        _ => priority.ToString().ToLowerInvariant()
    };

    private static string FormatEstimate(int minutes)
    {
        if (minutes < 60) return $"{minutes} мин";
        var hours = minutes / 60;
        var rest = minutes % 60;
        return rest == 0 ? $"{hours} ч" : $"{hours} ч {rest} мин";
    }

}
