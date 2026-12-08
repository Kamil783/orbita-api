using Orbita.Domain.Enums;
using Orbita.Domain.ValueObjects;

namespace Orbita.Domain.Entities;

/// <summary>
/// Событие с явным интервалом времени. Моменты хранятся в UTC, часовой пояс
/// определяет их локальное отображение. Интервал может занимать несколько дней.
/// </summary>
public class CalendarEvent
{
    public CalendarEventId Id { get; private set; } = default!;
    public TeamId TeamId { get; private set; } = default!;
    public UserId CreatorId { get; private set; } = default!;
    public string Title { get; private set; } = default!;
    public DateTime StartsAtUtc { get; private set; }
    public DateTime EndsAtUtc { get; private set; }
    public string TimeZoneId { get; private set; } = default!;
    public CalendarEventVisibility Visibility { get; private set; }
    public CalendarEventColor Color { get; private set; }
    public string? Location { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
 
    public long Version { get; private set; }

    private CalendarEvent() { }

    public static CalendarEvent Create(
        UserId creatorId, TeamId teamId, string title,
        DateTime startsAtUtc, DateTime endsAtUtc, string timeZoneId,
        CalendarEventVisibility visibility, CalendarEventColor color, string? location = null)
    {
        ValidateOwnership(creatorId, teamId);
        var now = DateTime.UtcNow;
        var calendarEvent = new CalendarEvent
        {
            Id = new CalendarEventId(Guid.NewGuid()),
            CreatorId = creatorId,
            TeamId = teamId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Version = 1
        };
        calendarEvent.ApplyDetails(title, startsAtUtc, endsAtUtc, timeZoneId, visibility, color, location);
        return calendarEvent;
    }

    public static CalendarEvent Restore(
        CalendarEventId id, UserId creatorId, TeamId teamId, string title,
        DateTime startsAtUtc, DateTime endsAtUtc, string timeZoneId,
        CalendarEventVisibility visibility, CalendarEventColor color, string? location,
        DateTime createdAtUtc, DateTime updatedAtUtc, long version)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (id.Id == Guid.Empty)
            throw new ArgumentException("Event ID is required.", nameof(id));
        ValidateOwnership(creatorId, teamId);
        ValidateUtc(createdAtUtc, nameof(createdAtUtc));
        ValidateUtc(updatedAtUtc, nameof(updatedAtUtc));
        if (updatedAtUtc < createdAtUtc)
            throw new ArgumentException("Update time cannot precede creation time.", nameof(updatedAtUtc));
        if (version <= 0)
            throw new ArgumentOutOfRangeException(nameof(version), "Version must be positive.");

        var calendarEvent = new CalendarEvent
        {
            Id = id,
            CreatorId = creatorId,
            TeamId = teamId,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = updatedAtUtc,
            Version = version
        };
        calendarEvent.ApplyDetails(title, startsAtUtc, endsAtUtc, timeZoneId, visibility, color, location);
        return calendarEvent;
    }

    /// <summary>
    /// Полностью заменяет редактируемые поля; null очищает место события.
    /// </summary>
    public void Update(
        string title, DateTime startsAtUtc, DateTime endsAtUtc, string timeZoneId,
        CalendarEventVisibility visibility, CalendarEventColor color, string? location)
    {
        ApplyDetails(title, startsAtUtc, endsAtUtc, timeZoneId, visibility, color, location);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    private void ApplyDetails(
        string title, DateTime startsAtUtc, DateTime endsAtUtc, string timeZoneId,
        CalendarEventVisibility visibility, CalendarEventColor color, string? location)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.", nameof(title));
        var normalizedTitle = title.Trim();
        if (normalizedTitle.Length > 200)
            throw new ArgumentException("Title cannot exceed 200 characters.", nameof(title));

        ValidateUtc(startsAtUtc, nameof(startsAtUtc));
        ValidateUtc(endsAtUtc, nameof(endsAtUtc));
        if (endsAtUtc <= startsAtUtc)
            throw new ArgumentException("End time must be later than start time.", nameof(endsAtUtc));

        var normalizedTimeZoneId = NormalizeTimeZoneId(timeZoneId);
        if (!Enum.IsDefined(visibility))
            throw new ArgumentOutOfRangeException(nameof(visibility), "Unknown event visibility.");
        if (!Enum.IsDefined(color))
            throw new ArgumentOutOfRangeException(nameof(color), "Unknown event color.");

        var normalizedLocation = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
        if (normalizedLocation?.Length > 256)
            throw new ArgumentException("Location cannot exceed 256 characters.", nameof(location));

        Title = normalizedTitle;
        StartsAtUtc = startsAtUtc;
        EndsAtUtc = endsAtUtc;
        TimeZoneId = normalizedTimeZoneId;
        Visibility = visibility;
        Color = color;
        Location = normalizedLocation;
    }

    private static string NormalizeTimeZoneId(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            throw new ArgumentException("Time zone is required.", nameof(timeZoneId));
        var normalized = timeZoneId.Trim();
        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(normalized);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new ArgumentException("Time zone is invalid or unsupported.", nameof(timeZoneId), ex);
        }
        return normalized;
    }

    private static void ValidateOwnership(UserId creatorId, TeamId teamId)
    {
        ArgumentNullException.ThrowIfNull(creatorId);
        ArgumentNullException.ThrowIfNull(teamId);
        if (creatorId.Id == Guid.Empty)
            throw new ArgumentException("Creator ID is required.", nameof(creatorId));
        if (teamId.Id == Guid.Empty)
            throw new ArgumentException("Team ID is required.", nameof(teamId));
    }

    private static void ValidateUtc(DateTime value, string paramName)
    {
        if (value.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Time must be specified in UTC.", paramName);
    }
}
