using System.Text.Json;
using Orbita.Domain.Entities;
using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Infrastructure.Persistence;

internal sealed record WeekTaskSnapshotData(Guid Id, string Title, TodoItemPriority Priority, string Description,
    Guid CreatorId, Guid TeamId, DateTime CreatedAt, bool InWeek, bool IsCompleted, bool IsArchived,
    DateTime? DueDate, int? EstimateMinutes, int? ProgressPct, DateTime? OverdueNotifiedAt,
    Guid[] Assignees, SnapshotTimeEntry[] TimeEntries,
    bool IsRoutine = false, Guid? RoutineSourceTaskId = null, Guid? RoutineSourceWeekId = null)
{
    public static string Serialize(BacklogTask task) => JsonSerializer.Serialize(new WeekTaskSnapshotData(
        task.Id.Id, task.Title, task.Priority, task.Description, task.CreatorId.Id, task.TeamId.Id, task.CreatedAt,
        task.InWeek, task.IsCompleted, task.IsArchived, task.DueDate, task.EstimateMinutes, task.ProgressPct,
        task.OverdueNotifiedAt, task.Assignees.Select(x => x.Id).ToArray(), task.TimeEntries.Select(x =>
            new SnapshotTimeEntry(x.Id.Id, x.UserId.Id, x.Minutes, x.Description, x.CreatedAt)).ToArray(),
        task.IsRoutine, task.RoutineSourceTaskId?.Id, task.RoutineSourceWeekId?.Id));

    public static BacklogTask Deserialize(string json)
    {
        var data = JsonSerializer.Deserialize<WeekTaskSnapshotData>(json)
            ?? throw new InvalidOperationException("The week task snapshot is invalid.");
        return BacklogTask.Restore(new(data.Id), data.Title, data.Priority, data.Description, new(data.CreatorId),
            new(data.TeamId), data.CreatedAt, data.InWeek, data.IsCompleted, data.IsArchived, data.DueDate,
            data.EstimateMinutes, data.ProgressPct, data.OverdueNotifiedAt, data.Assignees.Select(x => new UserId(x)),
            data.TimeEntries.Select(x => TimeEntry.Restore(new(x.Id), new(data.Id), new(x.UserId), x.Minutes, x.Description, x.CreatedAt)),
            data.IsRoutine, data.RoutineSourceTaskId.HasValue ? new(data.RoutineSourceTaskId.Value) : null,
            data.RoutineSourceWeekId.HasValue ? new(data.RoutineSourceWeekId.Value) : null);
    }
}

internal sealed record SnapshotTimeEntry(Guid Id, Guid UserId, int Minutes, string? Description, DateTime CreatedAt);
