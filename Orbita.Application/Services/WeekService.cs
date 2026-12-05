using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;

namespace Orbita.Application.Services;

public class WeekService(IWeekRepository weekRepository, IBacklogTaskRepository backlogTaskRepository,
    ITodoItemRepository todoItemRepository, ITeamProvider teamProvider, IUnitOfWork unitOfWork, ITeamRepository teams) : IWeekService
{
    public async Task<Result<Week>> CreateNewWeekAsync(Guid userId, DateTime startDate, DateTime endDate, CancellationToken ct = default)
        => await CreateNewWeekForTeamAsync(await teamProvider.GetTeamIdAsync(userId, ct), userId, startDate, endDate, ct);

    public async Task<Result<List<(Week Week, List<BacklogTask> Tasks)>>> GetArchivesAsync(Guid userId, CancellationToken ct = default)
    {
        var teamId = await teamProvider.GetTeamIdAsync(userId, ct);
        var result = new List<(Week Week, List<BacklogTask> Tasks)>();
        foreach (var week in await weekRepository.GetArchivedAsync(teamId, ct))
            result.Add((week, await weekRepository.GetArchivedTasksAsync(week, ct)));
        return Result<List<(Week Week, List<BacklogTask> Tasks)>>.Ok(result);
    }

    public Task<List<Week>> GetWeeksByBacklogTaskAsync(Guid backlogTaskId, CancellationToken ct = default)
        => weekRepository.GetByBacklogTaskAsync(backlogTaskId, ct);

    public async Task<Week?> GetCurrentWeekAsync(Guid userId, CancellationToken ct = default)
        => await weekRepository.GetCurrentAsync(await teamProvider.GetTeamIdAsync(userId, ct), ct);

    public async Task<Result<Week>> CreateNewWeekForTeamAsync(Guid teamId, Guid? creatorId,
        DateTime startDate, DateTime endDate, CancellationToken ct = default)
    {
        if (startDate.TimeOfDay != TimeSpan.Zero || endDate.TimeOfDay != TimeSpan.Zero
            || startDate.DayOfWeek != DayOfWeek.Monday || endDate.Date != startDate.Date.AddDays(6))
            return Result<Week>.Fail("A week must run from Monday through Sunday, using dates without a time component.", ErrorType.Validation);
        return await unitOfWork.ExecuteAsync(async token =>
        {
            await todoItemRepository.LockTeamAsync(teamId, token);
            var current = await weekRepository.GetCurrentAsync(teamId, token);
            if (current is not null && startDate.Date <= current.EndDate.Date)
                return Result<Week>.Conflict("The new week must start after the current week ends.");

            var tasks = await backlogTaskRepository.GetByTeamAsync(teamId, token);
            var routines = tasks.Where(x => x.InWeek && x.IsRoutine).ToList();
            if (current is null && routines.Count > 0)
                return Result<Week>.Conflict("Routine work cannot be repeated because its current week is missing.");
            if (current is not null)
            {
                // Include carried work as well as finished work. Freeze it before changing any lifecycle flags.
                foreach (var task in tasks.Where(x => x.InWeek)) current.AddTask(task.Id);
                var members = current.TaskIds.Select(x => x.Id).ToHashSet();
                await weekRepository.ArchiveAsync(current, tasks.Where(x => members.Contains(x.Id.Id)).ToList(), token);
            }

            if (routines.Count > 0)
            {
                var members = (await teams.GetMemberIdsAsync(teamId, token)).ToHashSet();
                foreach (var routine in routines)
                {
                    var nextOccurrence = routine.CreateNextRoutineOccurrence(current!.Id,
                        routine.Assignees.Where(x => members.Contains(x.Id)));
                    await backlogTaskRepository.CreateAsync(nextOccurrence, token);
                }
            }
            // A routine's weekly occurrence ends even when unfinished; its new occurrence waits in the backlog.
            var archiveIds = tasks.Where(x => x.InWeek && (x.IsCompleted || x.IsRoutine)).Select(x => x.Id.Id).ToList();
            var cards = await todoItemRepository.GetByBacklogIdBatchAsync(archiveIds, token);
            await todoItemRepository.DeleteBatchAsync(cards.Select(x => x.Id.Id), token);
            await backlogTaskRepository.ArchiveBatchAsync(archiveIds, token);
            // Release the old active-week unique key before inserting the next row, in the same transaction.
            await unitOfWork.SaveChangesAsync(token);
            var next = Week.Create(creatorId.HasValue ? new(creatorId.Value) : null, new(teamId), startDate, endDate);
            foreach (var task in tasks.Where(x => x.InWeek && !x.IsCompleted && !x.IsRoutine)) next.AddTask(task.Id);
            return Result<Week>.Ok(await weekRepository.CreateAsync(next, token));
        }, ct);
    }
}
