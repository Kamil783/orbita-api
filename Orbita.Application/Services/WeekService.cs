using Orbita.Application.Abstractions;
using Orbita.Application.Abstractions.Repositories;
using Orbita.Application.Abstractions.Services;
using Orbita.Application.Models.Results;
using Orbita.Domain.Entities;

namespace Orbita.Application.Services;

public class WeekService(IWeekRepository weekRepository, IBacklogTaskRepository backlogTaskRepository,
    ITodoItemRepository todoItemRepository, ITeamProvider teamProvider, IUnitOfWork unitOfWork) : IWeekService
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
            if (current is not null)
            {
                // Include carried work as well as finished work. Freeze it before changing any lifecycle flags.
                foreach (var task in tasks.Where(x => x.InWeek)) current.AddTask(task.Id);
                var members = current.TaskIds.Select(x => x.Id).ToHashSet();
                await weekRepository.ArchiveAsync(current, tasks.Where(x => members.Contains(x.Id.Id)).ToList(), token);
            }

            var completedIds = tasks.Where(x => x.InWeek && x.IsCompleted).Select(x => x.Id.Id).ToList();
            var cards = await todoItemRepository.GetByBacklogIdBatchAsync(completedIds, token);
            await todoItemRepository.DeleteBatchAsync(cards.Select(x => x.Id.Id), token);
            await backlogTaskRepository.ArchiveBatchAsync(completedIds, token);
            // Release the old active-week unique key before inserting the next row, in the same transaction.
            await unitOfWork.SaveChangesAsync(token);
            var next = Week.Create(creatorId.HasValue ? new(creatorId.Value) : null, new(teamId), startDate, endDate);
            foreach (var task in tasks.Where(x => x.InWeek && !x.IsCompleted)) next.AddTask(task.Id);
            return Result<Week>.Ok(await weekRepository.CreateAsync(next, token));
        }, ct);
    }
}
