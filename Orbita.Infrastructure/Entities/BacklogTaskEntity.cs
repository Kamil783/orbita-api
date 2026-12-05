using Orbita.Domain.Enums;
using Orbita.Infrastructure.Entities.Mapping;

namespace Orbita.Infrastructure.Entities;

public class BacklogTaskEntity
{
    public Guid Id { get; set; }
    public string Title { get; set; } = default!;
    public TodoItemPriority Priority { get; set; }
    public string Description { get; set; } = string.Empty;

    public Guid CreatorId { get; set; }
    public Guid TeamId { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool InWeek { get; set; }
    public bool IsCompleted { get; set; }
    public bool IsArchived { get; set; }
    public bool IsRoutine { get; set; }
    public Guid? RoutineSourceTaskId { get; set; }
    public Guid? RoutineSourceWeekId { get; set; }

    public DateTime? DueDate { get; set; }
    public int? EstimateMinutes { get; set; }
    public int? ProgressPct { get; set; }
    public DateTime? OverdueNotifiedAt { get; set; }

    public ICollection<BacklogTaskAssigneeEntity> Assignees { get; set; } = [];
    public ICollection<BacklogTaskWeekEntity> BacklogTaskWeeks { get; set; } = [];
    public ICollection<TimeEntryEntity> TimeEntries { get; set; } = [];
}