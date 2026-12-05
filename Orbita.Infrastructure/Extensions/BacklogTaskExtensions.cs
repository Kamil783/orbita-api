using Orbita.Domain.Entities;
using Orbita.Domain.ValueObjects;
using Orbita.Infrastructure.Entities;
using Orbita.Infrastructure.Entities.Mapping;
using TimeEntry = Orbita.Domain.Entities.TimeEntry;

namespace Orbita.Infrastructure.Extensions;

public static class BacklogTaskExtensions
{
    public static BacklogTaskEntity ToEntity(this BacklogTask backlogTask)
    {
        return new BacklogTaskEntity
        {
            Id = backlogTask.Id.Id,
            Title = backlogTask.Title,
            Priority = backlogTask.Priority,
            Description = backlogTask.Description,
            CreatorId = backlogTask.CreatorId.Id,
            TeamId = backlogTask.TeamId.Id,
            CreatedAt = backlogTask.CreatedAt,
            InWeek = backlogTask.InWeek,
            IsCompleted = backlogTask.IsCompleted,
            IsArchived = backlogTask.IsArchived,
            IsRoutine = backlogTask.IsRoutine,
            RoutineSourceTaskId = backlogTask.RoutineSourceTaskId?.Id,
            RoutineSourceWeekId = backlogTask.RoutineSourceWeekId?.Id,
            DueDate = backlogTask.DueDate,
            EstimateMinutes = backlogTask.EstimateMinutes,
            ProgressPct = backlogTask.ProgressPct,
            OverdueNotifiedAt = backlogTask.OverdueNotifiedAt,
            Assignees = backlogTask.Assignees
                .Select(a => new BacklogTaskAssigneeEntity
                {
                    BacklogTaskId = backlogTask.Id.Id,
                    UserId = a.Id
                })
                .ToList()
        };
    }

    public static BacklogTask ToDomain(this BacklogTaskEntity entity)
    {
        return BacklogTask.Restore(
             id: new BacklogTaskId(entity.Id),
             title: entity.Title,
             priority: entity.Priority,
             description: entity.Description,
             creatorId: new UserId(entity.CreatorId),
             teamId: new TeamId(entity.TeamId),
             createdAt: entity.CreatedAt,
             inWeek: entity.InWeek,
             isCompleted: entity.IsCompleted,
             isArchived: entity.IsArchived,
             dueDate: entity.DueDate,
             estimateMinutes: entity.EstimateMinutes,
             progressPct: entity.ProgressPct,
             overdueNotifiedAt: entity.OverdueNotifiedAt,
             assignees: entity.Assignees.Select(a => new UserId(a.UserId)),
             timeEntries: entity.TimeEntries.Select(t => t.ToDomain()),
             isRoutine: entity.IsRoutine,
             routineSourceTaskId: entity.RoutineSourceTaskId.HasValue ? new BacklogTaskId(entity.RoutineSourceTaskId.Value) : null,
             routineSourceWeekId: entity.RoutineSourceWeekId.HasValue ? new WeekId(entity.RoutineSourceWeekId.Value) : null
         );
    }
}
