using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Domain.Entities;

public class BacklogTask
{
    public BacklogTaskId Id { get; private set; }
    public string Title { get; private set; }
    public TodoItemPriority Priority { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public UserId CreatorId { get; private set; }
    public TeamId TeamId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public bool InWeek { get; private set; }
    public bool IsCompleted { get; private set; }
    public bool IsArchived { get; private set; }
    public bool IsRoutine { get; private set; }
    /// <summary>Read-only provenance of a server-generated weekly occurrence.</summary>
    public BacklogTaskId? RoutineSourceTaskId { get; private set; }
    public WeekId? RoutineSourceWeekId { get; private set; }

    public DateTime? DueDate { get; private set; }
    public int? EstimateMinutes { get; private set; }
    public int? ProgressPct { get; private set; }

    /// <summary>
    /// Когда был отправлен Alert о просрочке. null - ещё не отправлялся.
    /// Сбрасывается при изменении DueDate, чтобы повторно уведомить, если задача снова станет просроченной.
    /// </summary>
    public DateTime? OverdueNotifiedAt { get; private set; }

    private readonly List<UserId> _assignees = [];
    public IReadOnlyCollection<UserId> Assignees => _assignees.AsReadOnly();

    //private readonly List<WeekId> _weeks = new List<WeekId>();
    //public IReadOnlyCollection<WeekId> Weeks => _weeks.AsReadOnly();

    private readonly List<TimeEntry> _timeEntries = [];
    public IReadOnlyCollection<TimeEntry> TimeEntries => _timeEntries.AsReadOnly();
    public int LoggedMinutes => _timeEntries.Sum(e => e.Minutes);

    public bool TrackProgress => ProgressPct is not null;

    private BacklogTask(
        BacklogTaskId id,
        string title,
        TodoItemPriority priority,
        string description,
        UserId creatorId,
        TeamId teamId,
        DateTime createdAt,
        bool inWeek,
        bool isCompleted,
        bool isArchived,
        DateTime? dueDate,
        int? estimateMinutes,
        int? progressPct,
        DateTime? overdueNotifiedAt,
        IEnumerable<UserId> assignees,
        IEnumerable<TimeEntry>? timeEntries = null,
        bool isRoutine = false, BacklogTaskId? routineSourceTaskId = null, WeekId? routineSourceWeekId = null)
    {
        Id = id;
        Title = title;
        Priority = priority;
        Description = description;
        CreatorId = creatorId;
        TeamId = teamId;
        CreatedAt = createdAt;
        InWeek = inWeek;
        IsCompleted = isCompleted;
        IsArchived = isArchived;
        IsRoutine = isRoutine;
        RoutineSourceTaskId = routineSourceTaskId;
        RoutineSourceWeekId = routineSourceWeekId;
        DueDate = NormalizeToUtc(dueDate);
        EstimateMinutes = estimateMinutes;
        ProgressPct = progressPct;
        OverdueNotifiedAt = NormalizeToUtc(overdueNotifiedAt);
        _assignees = [.. assignees];
        _timeEntries = timeEntries is not null ? [.. timeEntries] : [];
    }

    public static BacklogTask Restore(
        BacklogTaskId id,
        string title,
        TodoItemPriority priority,
        string description,
        UserId creatorId,
        TeamId teamId,
        DateTime createdAt,
        bool inWeek,
        bool isCompleted,
        bool isArchived,
        DateTime? dueDate,
        int? estimateMinutes,
        int? progressPct,
        DateTime? overdueNotifiedAt,
        IEnumerable<UserId> assignees,
        IEnumerable<TimeEntry>? timeEntries = null,
        bool isRoutine = false, BacklogTaskId? routineSourceTaskId = null, WeekId? routineSourceWeekId = null)
    {
        return new BacklogTask(
            id,
            title,
            priority,
            description,
            creatorId,
            teamId,
            createdAt,
            inWeek,
            isCompleted,
            isArchived,
            dueDate,
            estimateMinutes,
            progressPct,
            overdueNotifiedAt,
            assignees,
            timeEntries, isRoutine, routineSourceTaskId, routineSourceWeekId);
    }

    public static BacklogTask Create(
        string title,
        TodoItemPriority priority,
        string description,
        UserId creatorId,
        TeamId teamId,
        DateTime? dueDate,
        int? estimateMinutes,
        int? progressPct,
        IEnumerable<UserId> assignees, bool isRoutine = false)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.", nameof(title));

        if (estimateMinutes is < 0)
            throw new ArgumentOutOfRangeException(nameof(estimateMinutes), "Estimate cannot be negative.");

        if (progressPct is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(progressPct), "Progress must be between 0 and 100.");

        return new BacklogTask(
            new BacklogTaskId(Guid.NewGuid()),
            title,
            priority,
            description,
            creatorId,
            teamId,
            DateTime.UtcNow,
            false,
            false,
            false,
            dueDate,
            estimateMinutes,
            progressPct,
            overdueNotifiedAt: null,
            assignees, isRoutine: isRoutine);
    }

    public void SetIsRoutine(bool isRoutine) => IsRoutine = isRoutine;

    /// <summary>Start a fresh backlog occurrence; the original keeps its actual completion and work log.</summary>
    public BacklogTask CreateNextRoutineOccurrence(WeekId closedWeekId, IEnumerable<UserId> assignees)
    {
        ArgumentNullException.ThrowIfNull(closedWeekId);
        if (closedWeekId.Id == Guid.Empty)
            throw new ArgumentException("The closing week must have an identifier.", nameof(closedWeekId));
        if (!IsRoutine || !InWeek || IsArchived)
            throw new InvalidOperationException("Only an active routine task on the closing week can be repeated.");

        var next = Create(Title, Priority, Description, CreatorId, TeamId, dueDate: null,
            EstimateMinutes, TrackProgress ? 0 : null, assignees.Distinct(), isRoutine: true);
        next.RoutineSourceTaskId = Id;
        next.RoutineSourceWeekId = closedWeekId;
        return next;
    }

    public void SetDueDate(DateTime? dueDate)
    {
        var newValue = NormalizeToUtc(dueDate);
        if (DueDate != newValue)
        {
            // Сдвиг дедлайна — даём шанс повторно уведомить, если задача снова станет просроченной.
            OverdueNotifiedAt = null;
        }
        DueDate = newValue;
    }

    public void MarkOverdueNotified(DateTime utcNow)
    {
        OverdueNotifiedAt = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
    }

    public void SetEstimateMinutes(int? estimateMinutes)
    {
        if (estimateMinutes is < 0)
            throw new ArgumentOutOfRangeException(nameof(estimateMinutes), "Estimate cannot be negative.");

        EstimateMinutes = estimateMinutes;
    }

    public bool HasDeadline() => DueDate.HasValue;

    public bool IsOverdue(DateTime now)
    {
        if (!DueDate.HasValue || IsCompleted)
            return false;

        return DueDate.Value.Date < now.Date;
    }

    public bool IsDueToday(DateTime now)
    {
        if (!DueDate.HasValue)
            return false;

        return DueDate.Value.Date == now.Date;
    }

    public bool IsDueTomorrow(DateTime now)
    {
        if (!DueDate.HasValue)
            return false;

        return DueDate.Value.Date == now.Date.AddDays(1);
    }

    public void SetInWeek(bool inWeek)
    {
        InWeek = inWeek;
    }

    public void SetCompleted(bool completed)
    {
        IsCompleted = completed;
    }

    public void SetArchived(bool archived)
    {
        IsArchived = archived;
    }

    public void SetTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.", nameof(title));

        Title = title;
    }

    public void SetDescription(string description)
    {
        Description = description;
    }

    public void SetPriority(TodoItemPriority priority)
    {
        Priority = priority;
    }

    public void SetProgressPct(int? progressPct)
    {
        if (progressPct is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(progressPct), "Progress must be between 0 and 100.");
        ProgressPct = progressPct;
    }

    public void SetAssignees(IEnumerable<UserId> assignees)
    {
        _assignees.Clear();
        _assignees.AddRange(assignees);
    }

    private static DateTime? NormalizeToUtc(DateTime? dt)
    {
        if (dt is null) return null;
        return dt.Value.Kind == DateTimeKind.Utc
            ? dt
            : DateTime.SpecifyKind(dt.Value, DateTimeKind.Utc);
    }
}
